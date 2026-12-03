using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MinecartNetwork.Models;
using MinecartNetwork.Services;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace MinecartNetwork.Rendering;

public sealed class MinecartRenderer
{
    // The compact cart atlases contain native-resolution artwork surrounded
    // by padding; Miner and Rustic instead fill their high-resolution frames.
    // Keep integer scales and use a consistent scale for all four directions.
    private const int DetailedCartPixelScale = 2;
    private const int CompactCartTargetExtent = 88;
    private const int EntrancePixelScale = 2;

    // Ground artwork must not share depth zero with map decorations or
    // portals. SpriteBatch depth sorting is not stable for equal keys.
    // These fixed bands are independent of player position and viewport.
    private const float RailDepth = 0.00010f;
    private const float RailOverlapDepth = 0.00011f;
    private const float PortalGroundDepth = 0.00020f;
    private const float PreviewOutlineDepth = 0.997f;

    private readonly IModHelper helper;
    private readonly StationManager stations;
    private readonly PlacementManager placement;
    private readonly MinecartVisualAssets visualAssets;
    private readonly StationVisualStyleResolver styleResolver;

    public MinecartRenderer(
        IModHelper helper,
        IMonitor monitor,
        StationManager stations,
        LocationRegionService regions,
        PlacementManager placement,
        ModConfig config)
    {
        this.helper = helper;
        this.stations = stations;
        this.placement = placement;
        this.visualAssets = new MinecartVisualAssets(helper, monitor);
        this.styleResolver = new StationVisualStyleResolver(helper, regions, config);
    }

    public void OnRenderedWorld(object? sender, RenderedWorldEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        string locationName = Game1.currentLocation.NameOrUniqueName;

        foreach (MinecartStation station in this.stations.Stations)
        {
            if (!station.IsOperational
                || !station.HasPhysicalMinecart
                || !station.LocationName.Equals(locationName, StringComparison.OrdinalIgnoreCase))
                continue;

            this.DrawStationForStation(e.SpriteBatch, station, 1f, false);
        }

        this.DrawPlacementPreview(e.SpriteBatch);
    }

    public void OnRenderedHud(object? sender, RenderedHudEventArgs e)
    {
        if (!this.placement.IsPlacing || !Context.IsWorldReady || Game1.activeClickableMenu is not null)
            return;

        Point tile = this.placement.GetPreviewTile();
        bool valid = this.placement.CanPlaceAt(Game1.currentLocation, tile.X, tile.Y, out string reason);

        string status = valid
            ? this.helper.Translation.Get("placement.valid")
            : this.helper.Translation.Get("placement.invalid", new { reason });

        string titleKey = this.placement.IsRecovery ? "placement.recover-title" : this.placement.IsMoving ? "placement.move-title" : "placement.title";
        string controlsKey = this.placement.IsRecovery ? "placement.recover-controls" : this.placement.IsMoving ? "placement.move-controls" : "placement.controls";

        string text = string.Join(
            Environment.NewLine,
            this.helper.Translation.Get(titleKey, new
            {
                name = this.placement.PendingName,
                category = this.placement.PendingCategory
            }),
            this.helper.Translation.Get(controlsKey),
            this.helper.Translation.Get("placement.options", new
            {
                tracks = this.placement.HasTracks ? this.helper.Translation.Get("common.on") : this.helper.Translation.Get("common.off"),
                hole = this.placement.HasWallHole ? this.helper.Translation.Get("common.on") : this.helper.Translation.Get("common.off")
            }),
            this.helper.Translation.Get("placement.geometry", new
            {
                direction = this.GetDirectionLabel(this.placement.StationDirection),
                length = this.placement.TrackLength
            }),
            status
        );

        Vector2 size = Game1.smallFont.MeasureString(text);
        Rectangle panel = new(16, 16, (int)size.X + 28, (int)size.Y + 24);

        e.SpriteBatch.Draw(Game1.staminaRect, panel, Color.Black * 0.72f);
        e.SpriteBatch.DrawString(Game1.smallFont, text, new Vector2(30, 28), Color.White);
    }

    internal void DrawStationForStation(
        SpriteBatch batch,
        MinecartStation station,
        float alpha,
        bool invalid,
        bool includeCart = true)
    {
        if (!station.HasPhysicalMinecart)
            return;

        ResolvedStationVisualStyles visuals = this.styleResolver.Resolve(station);
        this.DrawStationCore(
            batch,
            station.VisualTileX!.Value,
            station.VisualTileY!.Value,
            station.StationDirection,
            station.TrackLength,
            station.HasTracks,
            station.HasWallHole,
            alpha,
            invalid,
            visuals,
            includeCart
        );
    }

    internal void DrawMinecartForStation(
        SpriteBatch batch,
        MinecartStation station,
        float alpha,
        bool invalid,
        float layerDepth)
    {
        if (!station.HasPhysicalMinecart)
            return;

        ResolvedStationVisualStyles visuals = this.styleResolver.Resolve(station);
        this.DrawMinecartSprite(
            batch,
            station.VisualTileX!.Value,
            station.VisualTileY!.Value,
            station.StationDirection,
            visuals.MinecartStyle,
            visuals.TrackStyle,
            alpha,
            invalid,
            layerDepth
        );
    }

    internal void DrawPlacementPreview(SpriteBatch batch)
    {
        if (!this.placement.IsPlacing || !Context.IsWorldReady || Game1.activeClickableMenu is not null)
            return;

        Point tile = this.placement.GetPreviewTile();
        bool valid = this.placement.CanPlaceAt(Game1.currentLocation, tile.X, tile.Y, out _);

        this.DrawPlacementFootprint(batch, tile.X, tile.Y, valid);
        this.DrawStationCore(
            batch,
            tile.X,
            tile.Y,
            this.placement.StationDirection,
            this.placement.TrackLength,
            this.placement.HasTracks,
            this.placement.HasWallHole,
            0.62f,
            !valid,
            this.styleResolver.Resolve(this.placement.MovingStation),
            includeCart: true
        );
    }

    private void DrawStationCore(
        SpriteBatch batch,
        int tileX,
        int tileY,
        int direction,
        int trackLength,
        bool hasTracks,
        bool hasWallHole,
        float alpha,
        bool invalid,
        ResolvedStationVisualStyles visuals,
        bool includeCart)
    {
        direction = StationGeometry.NormalizeDirection(direction);
        trackLength = Math.Clamp(trackLength, StationGeometry.MinTrackLength, StationGeometry.MaxTrackLength);
        Color tint = (invalid ? new Color(255, 105, 105) : Color.White) * alpha;

        if (hasTracks)
        {
            Texture2D? tracks = this.visualAssets.GetTracks(visuals.TrackStyle);
            Rectangle source = this.visualAssets.GetTrackSourceRect(direction);

            for (int segment = trackLength; segment >= 1; segment--)
            {
                Point segmentTile = this.GetTrackSegmentTile(tileX, tileY, direction, segment);
                Rectangle logicalTrack = this.WorldToScreen(StationGeometry.GetTilePixelBounds(segmentTile));

                this.DrawTrackVisual(
                    batch,
                    tracks,
                    source,
                    logicalTrack,
                    direction,
                    extendIntoEntrance: hasWallHole && segment == trackLength,
                    tint,
                    alpha,
                    invalid
                );
            }

            Rectangle logicalCartTrack = this.WorldToScreen(
                StationGeometry.GetCartPixelBounds(tileX, tileY, direction)
            );

            this.DrawCartTrack(
                batch,
                tracks,
                source,
                logicalCartTrack,
                direction,
                visuals,
                hasRearConnection: trackLength > 0 || hasWallHole,
                extendIntoEntrance: hasWallHole && trackLength == 0,
                tint,
                alpha,
                invalid
            );
        }

        if (hasWallHole)
        {
            int effectiveLength = hasTracks ? trackLength : 0;
            IReadOnlyList<Point> holeTiles = StationGeometry.GetHoleTiles(tileX, tileY, direction, effectiveLength);
            Rectangle logicalHole = this.GetScreenBounds(holeTiles);
            // Sort the portal from its world-space foot, not its screen Y.
            // A tiny X tie-breaker keeps adjacent portals deterministic.
            Point holeTile = holeTiles[0];
            float portalDepth = Math.Clamp(
                ((holeTile.Y + 1) * Game1.tileSize + 0.25f) / 10000f
                    + Math.Clamp(holeTile.X, 0, 1000) * 0.00000001f,
                PortalGroundDepth, 0.998f);
            Texture2D? entrance = this.visualAssets.GetWallHole(visuals.EntranceStyle);
            Rectangle source = this.visualAssets.GetEntranceSourceRect(direction);
            Rectangle entranceBounds = this.GetEntranceSpriteBounds(logicalHole, direction, entrance, source);

            if (entrance is not null)
            {
                this.DrawTextureRegion(
                    batch,
                    entrance,
                    source,
                    entranceBounds,
                    tint,
                    portalDepth
                );
            }
            else
            {
                this.DrawFallbackEntrance(batch, entranceBounds, direction, alpha, invalid, portalDepth);
            }
        }

        if (includeCart)
        {
            this.DrawMinecartSprite(
                batch,
                tileX,
                tileY,
                direction,
                visuals.MinecartStyle,
                visuals.TrackStyle,
                alpha,
                invalid,
                0.999f
            );
        }
    }

    private void DrawMinecartSprite(
        SpriteBatch batch,
        int tileX,
        int tileY,
        int direction,
        string style,
        string trackStyle,
        float alpha,
        bool invalid,
        float layerDepth)
    {
        direction = StationGeometry.NormalizeDirection(direction);
        Rectangle logicalCart = this.WorldToScreen(
            StationGeometry.GetCartPixelBounds(tileX, tileY, direction)
        );
        Texture2D? minecart = this.visualAssets.GetMinecart(style);
        Rectangle source = this.visualAssets.GetMinecartSourceRect(direction);
        Rectangle minecartBounds = this.GetMinecartSpriteBounds(logicalCart, direction, style, trackStyle, minecart, source);
        Color tint = (invalid ? new Color(255, 105, 105) : Color.White) * alpha;

        if (minecart is not null)
        {
            batch.Draw(
                minecart,
                minecartBounds,
                source,
                tint,
                0f,
                Vector2.Zero,
                SpriteEffects.None,
                layerDepth
            );
        }
        else
        {
            this.DrawFallbackMinecart(batch, minecartBounds, direction, alpha, invalid, layerDepth);
        }
    }

    private void DrawCartTrack(
        SpriteBatch batch, Texture2D? tracks, Rectangle source, Rectangle tile,
        int direction, ResolvedStationVisualStyles visuals, bool hasRearConnection,
        bool extendIntoEntrance, Color tint, float alpha, bool invalid)
    {
        if (tracks is null)
        {
            this.DrawTrackVisual(batch, tracks, source, tile, direction,
                extendIntoEntrance, tint, alpha, invalid);
            return;
        }

        Texture2D? cart = this.visualAssets.GetMinecart(visuals.MinecartStyle);
        Rectangle cartSource = this.visualAssets.GetMinecartSourceRect(direction);
        Rectangle cartBounds = this.GetMinecartSpriteBounds(tile, direction,
            visuals.MinecartStyle, visuals.TrackStyle, cart, cartSource);
        Rectangle ink = cart is null
            ? new Rectangle(0, 0, cartSource.Width, cartSource.Height)
            : this.visualAssets.GetOpaqueBounds(cart, cartSource);
        int cartScale = this.GetCartPixelScale(visuals.MinecartStyle, cart);
        Rectangle visible = new(cartBounds.X + ink.X * cartScale,
            cartBounds.Y + ink.Y * cartScale, ink.Width * cartScale, ink.Height * cartScale);

        // Only trim the exposed end of the cart's rail tile. Keep the rear
        // full length whenever it connects to another segment or the portal.
        bool vertical = StationGeometry.NormalizeDirection(direction) is 0 or 2;
        bool forwardPositive = StationGeometry.NormalizeDirection(direction) is 1 or 2;
        int tileStart = vertical ? tile.Top : tile.Left;
        int tileLength = vertical ? tile.Height : tile.Width;
        int sourceLength = vertical ? source.Height : source.Width;
        int visibleStart = (vertical ? visible.Top : visible.Left) - tileStart;
        int visibleEnd = (vertical ? visible.Bottom : visible.Right) - tileStart;
        int start = hasRearConnection && forwardPositive ? 0
            : Math.Clamp((int)Math.Floor(visibleStart * sourceLength / (double)tileLength), 0, sourceLength - 1);
        int end = hasRearConnection && !forwardPositive ? sourceLength
            : Math.Clamp((int)Math.Ceiling(visibleEnd * sourceLength / (double)tileLength), start + 1, sourceLength);

        // Crop in native source pixels; do not stretch the rail pattern.
        int worldStart = start * tileLength / sourceLength;
        int worldEnd = end * tileLength / sourceLength;
        Rectangle clippedSource = vertical
            ? new Rectangle(source.X, source.Y + start, source.Width, end - start)
            : new Rectangle(source.X + start, source.Y, end - start, source.Height);
        Rectangle clippedDestination = vertical
            ? new Rectangle(tile.X, tile.Y + worldStart, tile.Width, worldEnd - worldStart)
            : new Rectangle(tile.X + worldStart, tile.Y, worldEnd - worldStart, tile.Height);
        this.DrawTextureRegion(batch, tracks, clippedSource, clippedDestination, tint, RailDepth);

        if (extendIntoEntrance)
            this.DrawTextureRegion(batch, tracks,
                this.GetTrackEntranceOverlapSource(source, direction),
                this.GetTrackEntranceOverlapBounds(tile, direction), tint, RailOverlapDepth);
    }

    private void DrawTrackVisual(
        SpriteBatch batch,
        Texture2D? tracks,
        Rectangle source,
        Rectangle logicalBounds,
        int direction,
        bool extendIntoEntrance,
        Color tint,
        float alpha,
        bool invalid)
    {
        Rectangle destination = this.GetTrackSpriteBounds(logicalBounds);

        if (tracks is not null)
            this.DrawTextureRegion(batch, tracks, source, destination, tint, RailDepth);
        else
            this.DrawFallbackTracks(batch, destination, direction, alpha, invalid, RailDepth);

        if (!extendIntoEntrance)
            return;

        Rectangle overlapBounds = this.GetTrackEntranceOverlapBounds(logicalBounds, direction);

        if (tracks is not null)
        {
            this.DrawTextureRegion(
                batch,
                tracks,
                this.GetTrackEntranceOverlapSource(source, direction),
                overlapBounds,
                tint,
                RailOverlapDepth
            );
        }
        else
        {
            this.DrawFallbackTracks(batch, overlapBounds, direction, alpha, invalid, RailOverlapDepth);
        }
    }

    private Point GetTrackSegmentTile(int tileX, int tileY, int direction, int segment)
    {
        Point forward = StationGeometry.GetForwardVector(direction);
        Point back = new(-forward.X, -forward.Y);
        return new Point(tileX + back.X * segment, tileY + back.Y * segment);
    }

    private void DrawTextureRegion(
        SpriteBatch batch,
        Texture2D texture,
        Rectangle source,
        Rectangle destination,
        Color tint,
        float layerDepth)
    {
        batch.Draw(texture, destination, source, tint, 0f, Vector2.Zero, SpriteEffects.None, layerDepth);
    }

    private Rectangle GetEntranceSpriteBounds(
        Rectangle tile, int direction, Texture2D? texture, Rectangle source)
    {
        int scale = EntrancePixelScale;
        Rectangle ink = texture is null
            ? new Rectangle(0, 0, source.Width, source.Height)
            : this.visualAssets.GetOpaqueBounds(texture, source);
        int x = tile.Center.X - (ink.Left + ink.Right) * scale / 2;
        int y = tile.Bottom - ink.Bottom * scale;

        // Attach the visible portal edge to the adjacent rail tile.
        switch (StationGeometry.NormalizeDirection(direction))
        {
            case 0:
                y = tile.Top - ink.Top * scale;
                break;
            case 1:
                x = tile.Right - ink.Right * scale;
                break;
            case 3:
                x = tile.Left - ink.Left * scale;
                break;
        }

        return new Rectangle(x, y, source.Width * scale, source.Height * scale);
    }

    private Rectangle GetTrackSpriteBounds(Rectangle logicalBounds)
        => logicalBounds;

    private Rectangle GetTrackEntranceOverlapBounds(Rectangle logicalBounds, int direction)
    {
        Rectangle groundBounds = this.GetTrackSpriteBounds(logicalBounds);
        int overlap = Game1.tileSize / 2;
        Point forward = StationGeometry.GetForwardVector(direction);
        Point back = new(-forward.X, -forward.Y);

        if (back.X < 0)
        {
            return new Rectangle(
                groundBounds.X - overlap,
                groundBounds.Y,
                overlap,
                groundBounds.Height
            );
        }

        if (back.X > 0)
        {
            return new Rectangle(
                groundBounds.Right,
                groundBounds.Y,
                overlap,
                groundBounds.Height
            );
        }

        if (back.Y < 0)
        {
            return new Rectangle(
                groundBounds.X,
                groundBounds.Y - overlap,
                groundBounds.Width,
                overlap
            );
        }

        return new Rectangle(
            groundBounds.X,
            groundBounds.Bottom,
            groundBounds.Width,
            overlap
        );
    }

    private Rectangle GetTrackEntranceOverlapSource(Rectangle source, int direction)
    {
        Point forward = StationGeometry.GetForwardVector(direction);
        Point back = new(-forward.X, -forward.Y);

        if (back.X < 0)
            return new Rectangle(source.X, source.Y, source.Width / 2, source.Height);

        if (back.X > 0)
        {
            return new Rectangle(
                source.Right - source.Width / 2,
                source.Y,
                source.Width / 2,
                source.Height
            );
        }

        if (back.Y < 0)
            return new Rectangle(source.X, source.Y, source.Width, source.Height / 2);

        return new Rectangle(
            source.X,
            source.Bottom - source.Height / 2,
            source.Width,
            source.Height / 2
        );
    }

    private Rectangle GetMinecartSpriteBounds(
        Rectangle tile, int direction, string style, string trackStyle, Texture2D? texture, Rectangle source)
    {
        int scale = this.GetCartPixelScale(style, texture);
        Rectangle ink = texture is null
            ? new Rectangle(0, 0, source.Width, source.Height)
            : this.visualAssets.GetOpaqueBounds(texture, source);
        bool vertical = StationGeometry.NormalizeDirection(direction) is 0 or 2;

        // Measure the selected rail atlas rather than assuming every style
        // has identical padding. Use the same anchor with tracks hidden.
        Rectangle railFrame = this.visualAssets.GetTrackSourceRect(direction);
        Texture2D? rail = this.visualAssets.GetTracks(trackStyle);
        Rectangle railInk = rail is null
            ? new Rectangle(0, 0, railFrame.Width, railFrame.Height)
            : this.visualAssets.GetOpaqueBounds(rail, railFrame);
        int railCenterX = vertical
            ? tile.Left + (railInk.Left + railInk.Right) * tile.Width / (2 * railFrame.Width)
            : tile.Center.X;
        int railBaseY = vertical
            ? tile.Bottom - tile.Height / 8
            : tile.Top + railInk.Bottom * tile.Height / railFrame.Height - tile.Height / railFrame.Height;

        // The large, detailed frames have asymmetric upper bodies. Center
        // the lower running gear on the rails instead of the upper silhouette.
        int cartAnchorX2 = ink.Left + ink.Right;
        string normalized = ModConfig.NormalizeStationVisualStyle(style);
        if (texture is not null &&
            (normalized.Equals(ModConfig.StationVisualMiner, StringComparison.OrdinalIgnoreCase)
             || normalized.Equals(ModConfig.StationVisualRustic, StringComparison.OrdinalIgnoreCase)))
        {
            int lowerHeight = Math.Max(1, ink.Height / 3);
            Rectangle lowerFrame = new(source.X, source.Y + ink.Bottom - lowerHeight,
                source.Width, lowerHeight);
            Rectangle lowerInk = this.visualAssets.GetOpaqueBounds(texture, lowerFrame);
            int lowerCenterX2 = lowerInk.Left + lowerInk.Right;
            cartAnchorX2 = Math.Clamp(lowerCenterX2, cartAnchorX2 - 4, cartAnchorX2 + 4);

            // For vertical rails, the detailed carts have a shallower
            // projected body than the Current sprite. Matching the bottom
            // of their silhouettes alone places the body too far forward.
            // Match the reference body's longitudinal center instead, while
            // retaining the wheel alignment across the rail and the existing
            // integer pixel scale. Side-facing carts keep their rail-base Y.
            if (vertical)
            {
                string referenceStyle = ModConfig.StationVisualLegacyCurrent;
                Texture2D? reference = this.visualAssets.GetMinecart(referenceStyle);
                if (reference is not null)
                {
                    Rectangle referenceInk = this.visualAssets.GetOpaqueBounds(reference, source);
                    int referenceScale = this.GetCartPixelScale(referenceStyle, reference);
                    int referenceHeight = referenceInk.Height * referenceScale;
                    int detailedHeight = ink.Height * scale;
                    int longitudinalOffset = (detailedHeight - referenceHeight) / 2;

                    // Keep the correction small so the cart remains on its
                    // own rail tile. Snap to whole sprite pixels.
                    int maxOffset = tile.Height / 4;
                    longitudinalOffset = Math.Clamp(longitudinalOffset, -maxOffset, maxOffset);
                    railBaseY += (int)Math.Round(longitudinalOffset / (double)scale) * scale;
                }
            }
        }

        return new Rectangle(
            railCenterX - cartAnchorX2 * scale / 2,
            railBaseY - ink.Bottom * scale,
            source.Width * scale,
            source.Height * scale
        );
    }

    private int GetCartPixelScale(string style, Texture2D? texture)
    {
        if (texture is null)
            return DetailedCartPixelScale;

        string normalized = ModConfig.NormalizeStationVisualStyle(style);
        if (normalized.Equals(ModConfig.StationVisualMiner, StringComparison.OrdinalIgnoreCase)
            || normalized.Equals(ModConfig.StationVisualRustic, StringComparison.OrdinalIgnoreCase))
        {
            // These detailed atlases already have larger visible drawings.
            // Retain their size and correct only their ground anchor.
            return DetailedCartPixelScale;
        }

        // Derive one integer scale from the largest opaque extent in all
        // four directions. Padding must not make a compact cart look tiny,
        // and rotating it must not change its pixel scale.
        int maxExtent = 1;
        for (int direction = 0; direction < 4; direction++)
        {
            Rectangle frame = this.visualAssets.GetMinecartSourceRect(direction);
            Rectangle ink = this.visualAssets.GetOpaqueBounds(texture, frame);
            maxExtent = Math.Max(maxExtent, Math.Max(ink.Width, ink.Height));
        }

        return Math.Clamp((int)Math.Round(CompactCartTargetExtent / (double)maxExtent), 3, 4);
    }

    private void DrawFallbackEntrance(SpriteBatch batch, Rectangle bounds, int direction, float alpha, bool invalid, float layerDepth)
    {
        Color frame = (invalid ? new Color(150, 55, 48) : new Color(120, 70, 38)) * alpha;
        Color dark = Color.Black * (0.82f * alpha);
        bool vertical = StationGeometry.NormalizeDirection(direction) is 0 or 2;

        Rectangle opening = vertical
            ? new Rectangle(bounds.Center.X - 18, bounds.Bottom - 64, 36, 64)
            : new Rectangle(bounds.Center.X - 34, bounds.Bottom - 54, 68, 36);

        this.Fill(batch, opening, dark, layerDepth);
        this.Outline(batch, opening, frame, 6, Math.Min(0.999f, layerDepth + 0.000001f));
    }

    private void DrawFallbackTracks(SpriteBatch batch, Rectangle bounds, int direction, float alpha, bool invalid, float layerDepth)
    {
        Color rail = (invalid ? new Color(180, 70, 65) : new Color(130, 125, 115)) * alpha;
        Color sleeper = (invalid ? new Color(145, 50, 45) : new Color(105, 65, 40)) * alpha;
        bool vertical = StationGeometry.NormalizeDirection(direction) is 0 or 2;

        if (vertical)
        {
            int centerX = bounds.Center.X;
            this.Fill(batch, new Rectangle(centerX - 10, bounds.Y, 4, bounds.Height), rail, layerDepth + 0.000001f);
            this.Fill(batch, new Rectangle(centerX + 6, bounds.Y, 4, bounds.Height), rail, layerDepth + 0.000001f);
            for (int y = bounds.Y + 6; y < bounds.Bottom; y += 16)
                this.Fill(batch, new Rectangle(centerX - 16, y, 32, 4), sleeper, layerDepth);
        }
        else
        {
            int centerY = bounds.Center.Y;
            this.Fill(batch, new Rectangle(bounds.X, centerY - 10, bounds.Width, 4), rail, layerDepth + 0.000001f);
            this.Fill(batch, new Rectangle(bounds.X, centerY + 6, bounds.Width, 4), rail, layerDepth + 0.000001f);
            for (int x = bounds.X + 6; x < bounds.Right; x += 16)
                this.Fill(batch, new Rectangle(x, centerY - 16, 4, 32), sleeper, layerDepth);
        }
    }

    private void DrawFallbackMinecart(SpriteBatch batch, Rectangle bounds, int direction, float alpha, bool invalid, float layerDepth)
    {
        Color outline = (invalid ? new Color(100, 30, 30) : new Color(45, 37, 33)) * alpha;
        Color wood = (invalid ? new Color(155, 55, 48) : new Color(120, 70, 42)) * alpha;
        bool vertical = StationGeometry.NormalizeDirection(direction) is 0 or 2;

        Rectangle body = vertical
            ? new Rectangle(bounds.Center.X - 22, bounds.Bottom - 44, 44, 36)
            : new Rectangle(bounds.Center.X - 30, bounds.Bottom - 36, 60, 28);

        this.Fill(batch, body, outline, layerDepth);
        this.Fill(batch, new Rectangle(body.X + 4, body.Y + 4, body.Width - 8, body.Height - 8), wood, Math.Min(1f, layerDepth + 0.000001f));
    }

    private void DrawPlacementFootprint(SpriteBatch batch, int tileX, int tileY, bool valid)
    {
        IReadOnlyList<Point> constructionTiles = StationGeometry.GetConstructionTiles(
            tileX,
            tileY,
            this.placement.StationDirection,
            this.placement.TrackLength,
            this.placement.HasTracks,
            this.placement.HasWallHole
        );

        Point arrival = StationGeometry.GetArrivalTile(tileX, tileY, this.placement.StationDirection);
        Color bodyColor = valid ? Color.CornflowerBlue * 0.45f : Color.Red * 0.5f;
        Color arrivalColor = valid ? Color.LimeGreen * 0.8f : Color.Red * 0.85f;

        foreach (Point tile in constructionTiles)
        {
            Rectangle world = StationGeometry.GetTilePixelBounds(tile);
            this.Outline(batch, this.WorldToScreen(world), bodyColor, 3, PreviewOutlineDepth);
        }

        this.Outline(
            batch,
            this.WorldToScreen(StationGeometry.GetTilePixelBounds(arrival)),
            arrivalColor,
            5,
            PreviewOutlineDepth
        );
    }

    private Rectangle GetScreenBounds(IReadOnlyList<Point> tiles)
    {
        int minX = tiles.Min(tile => tile.X);
        int minY = tiles.Min(tile => tile.Y);
        int maxX = tiles.Max(tile => tile.X);
        int maxY = tiles.Max(tile => tile.Y);

        Rectangle world = new(
            minX * Game1.tileSize,
            minY * Game1.tileSize,
            (maxX - minX + 1) * Game1.tileSize,
            (maxY - minY + 1) * Game1.tileSize
        );

        return this.WorldToScreen(world);
    }

    private Rectangle WorldToScreen(Rectangle world)
    {
        Vector2 origin = Game1.GlobalToLocal(Game1.viewport, new Vector2(world.X, world.Y));
        return new Rectangle((int)origin.X, (int)origin.Y, world.Width, world.Height);
    }

    private string GetDirectionLabel(int direction)
    {
        string key = StationGeometry.NormalizeDirection(direction) switch
        {
            0 => "direction.up",
            1 => "direction.right",
            2 => "direction.down",
            3 => "direction.left",
            _ => "direction.down"
        };

        return this.helper.Translation.Get(key);
    }

    private void Fill(SpriteBatch batch, Rectangle rectangle, Color color, float layerDepth)
    {
        batch.Draw(Game1.staminaRect, rectangle, null, color, 0f, Vector2.Zero, SpriteEffects.None, layerDepth);
    }

    private void Outline(SpriteBatch batch, Rectangle rectangle, Color color, int thickness, float layerDepth)
    {
        this.Fill(batch, new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, thickness), color, layerDepth);
        this.Fill(batch, new Rectangle(rectangle.X, rectangle.Bottom - thickness, rectangle.Width, thickness), color, layerDepth);
        this.Fill(batch, new Rectangle(rectangle.X, rectangle.Y, thickness, rectangle.Height), color, layerDepth);
        this.Fill(batch, new Rectangle(rectangle.Right - thickness, rectangle.Y, thickness, rectangle.Height), color, layerDepth);
    }
}
