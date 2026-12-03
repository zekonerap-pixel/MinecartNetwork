using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;

namespace MinecartNetwork.Rendering;

public sealed class MinecartVisualAssets
{
    // Source atlas geometry. Every style keeps these exact dimensions.
    // Four directional frames are stored in order: up, right, down, left.
    public const int EntranceFrameWidth = 48;
    public const int EntranceFrameHeight = 48;
    public const int MinecartFrameWidth = 32;
    public const int MinecartFrameHeight = 32;

    // tracks.png contains vertical then horizontal 16x16 frames.
    public const int TrackFrameSize = 16;

    public const int MinecartAtlasWidth = MinecartFrameWidth * 4;
    public const int MinecartAtlasHeight = MinecartFrameHeight;
    public const int EntranceAtlasWidth = EntranceFrameWidth * 4;
    public const int EntranceAtlasHeight = EntranceFrameHeight;
    public const int TrackAtlasWidth = TrackFrameSize * 2;
    public const int TrackAtlasHeight = TrackFrameSize;

    private readonly IModHelper helper;
    private readonly IMonitor? monitor;

    private readonly Dictionary<string, Texture2D> minecartVariants = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> trackVariants = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> entranceVariants = new(StringComparer.OrdinalIgnoreCase);

    private Texture2D? minecart;
    private Texture2D? tracks;
    private Texture2D? wallHole;
    private bool loaded;
    private readonly Dictionary<(Texture2D Texture, Rectangle Frame), Rectangle> opaqueBounds = new();

    public MinecartVisualAssets(IModHelper helper, IMonitor? monitor = null)
    {
        this.helper = helper;
        this.monitor = monitor;

        // Keep config.json functional even when Generic Mod Config Menu isn't installed.
        StationVisualSettings.Apply(helper.ReadConfig<ModConfig>());
    }

    public Texture2D? Minecart => this.GetMinecart(StationVisualSettings.MinecartStyle);
    public Texture2D? Tracks => this.GetTracks(StationVisualSettings.TrackStyle);
    public Texture2D? WallHole => this.GetWallHole(StationVisualSettings.EntranceStyle);

    public Texture2D? GetMinecart(string? style)
    {
        this.EnsureLoaded();
        return this.GetSelectedTexture(this.minecart, this.minecartVariants, style);
    }

    public Texture2D? GetTracks(string? style)
    {
        this.EnsureLoaded();
        return this.GetSelectedTexture(this.tracks, this.trackVariants, style);
    }

    public Texture2D? GetWallHole(string? style)
    {
        this.EnsureLoaded();
        return this.GetSelectedTexture(this.wallHole, this.entranceVariants, style);
    }

    public static string[] GetAvailableStyles(IModHelper helper)
    {
        var styles = new List<string>
        {
            ModConfig.StationVisualLegacyCurrent
        };

        string stylesRoot = Path.Combine(helper.DirectoryPath, "assets", "styles");
        if (!Directory.Exists(stylesRoot))
            return styles.ToArray();

        foreach (string directory in Directory
                     .EnumerateDirectories(stylesRoot)
                     .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
        {
            string? style = Path.GetFileName(directory);
            if (!ModConfig.IsSafeStationVisualStyleName(style))
                continue;

            bool complete = File.Exists(Path.Combine(directory, "minecart.png"))
                && File.Exists(Path.Combine(directory, "mine_entrance.png"))
                && File.Exists(Path.Combine(directory, "tracks.png"));

            if (complete && !styles.Contains(style, StringComparer.OrdinalIgnoreCase))
                styles.Add(style);
        }

        return styles.ToArray();
    }

    public Rectangle GetEntranceSourceRect(int direction)
    {
        int frame = NormalizeDirection(direction);
        return new Rectangle(frame * EntranceFrameWidth, 0, EntranceFrameWidth, EntranceFrameHeight);
    }

    public Rectangle GetMinecartSourceRect(int direction)
    {
        int frame = NormalizeDirection(direction);
        return new Rectangle(frame * MinecartFrameWidth, 0, MinecartFrameWidth, MinecartFrameHeight);
    }

    public Rectangle GetTrackSourceRect(int direction)
    {
        bool vertical = NormalizeDirection(direction) is 0 or 2;
        int x = vertical ? 0 : TrackFrameSize;
        return new Rectangle(x, 0, TrackFrameSize, TrackFrameSize);
    }

    // Cache frame bounds so transparent atlas padding cannot change ground anchors.
    public Rectangle GetOpaqueBounds(Texture2D texture, Rectangle frame)
    {
        var key = (texture, frame);
        if (this.opaqueBounds.TryGetValue(key, out Rectangle cached))
            return cached;

        Rectangle result = new(0, 0, frame.Width, frame.Height);
        try
        {
            var pixels = new Color[texture.Width * texture.Height];
            texture.GetData(pixels);
            int left = frame.Width, top = frame.Height, right = -1, bottom = -1;
            for (int y = 0; y < frame.Height; y++)
            for (int x = 0; x < frame.Width; x++)
            {
                if (pixels[(frame.Y + y) * texture.Width + frame.X + x].A == 0)
                    continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x);
                bottom = Math.Max(bottom, y);
            }
            if (right >= left && bottom >= top)
                result = new Rectangle(left, top, right - left + 1, bottom - top + 1);
        }
        catch (Exception ex)
        {
            this.monitor?.Log($"Couldn't measure sprite padding: {ex.Message}", LogLevel.Debug);
        }
        this.opaqueBounds[key] = result;
        return result;
    }

    public void Invalidate()
    {
        this.opaqueBounds.Clear();
        this.minecartVariants.Clear();
        this.trackVariants.Clear();
        this.entranceVariants.Clear();

        this.loaded = false;
        this.minecart = null;
        this.tracks = null;
        this.wallHole = null;
    }

    private void EnsureLoaded()
    {
        if (this.loaded)
            return;

        this.loaded = true;

        this.minecart = this.TryLoadValidated(
            "assets/minecart.png",
            MinecartAtlasWidth,
            MinecartAtlasHeight,
            "current minecart"
        );
        this.tracks = this.TryLoadValidated(
            "assets/tracks.png",
            TrackAtlasWidth,
            TrackAtlasHeight,
            "current tracks"
        );
        this.wallHole = this.TryLoadValidated(
            "assets/mine_entrance.png",
            EntranceAtlasWidth,
            EntranceAtlasHeight,
            "current entrance"
        );

        string[] availableStyles = GetAvailableStyles(this.helper);
        foreach (string style in availableStyles)
        {
            if (style.Equals(ModConfig.StationVisualLegacyCurrent, StringComparison.OrdinalIgnoreCase))
                continue;

            this.TryAddVariant(
                this.minecartVariants,
                style,
                $"assets/styles/{style}/minecart.png",
                MinecartAtlasWidth,
                MinecartAtlasHeight
            );
            this.TryAddVariant(
                this.trackVariants,
                style,
                $"assets/styles/{style}/tracks.png",
                TrackAtlasWidth,
                TrackAtlasHeight
            );
            this.TryAddVariant(
                this.entranceVariants,
                style,
                $"assets/styles/{style}/mine_entrance.png",
                EntranceAtlasWidth,
                EntranceAtlasHeight
            );
        }

        string loadedStyles = string.Join(
            ", ",
            availableStyles.Where(style =>
                style.Equals(ModConfig.StationVisualLegacyCurrent, StringComparison.OrdinalIgnoreCase)
                || (this.minecartVariants.ContainsKey(style)
                    && this.trackVariants.ContainsKey(style)
                    && this.entranceVariants.ContainsKey(style)))
        );

        this.monitor?.Log(
            $"Station visual styles recognized: {loadedStyles}.",
            LogLevel.Debug
        );
    }

    private void TryAddVariant(
        IDictionary<string, Texture2D> target,
        string style,
        string relativePath,
        int expectedWidth,
        int expectedHeight)
    {
        Texture2D? texture = this.TryLoadValidated(
            relativePath,
            expectedWidth,
            expectedHeight,
            $"'{style}'"
        );

        if (texture is not null)
            target[style] = texture;
    }

    private Texture2D? TryLoadValidated(
        string relativePath,
        int expectedWidth,
        int expectedHeight,
        string label)
    {
        string diskPath = Path.Combine(
            this.helper.DirectoryPath,
            relativePath.Replace('/', Path.DirectorySeparatorChar)
        );

        if (!File.Exists(diskPath))
        {
            this.monitor?.Log(
                $"Station visual asset not found for {label}: {relativePath}",
                LogLevel.Warn
            );
            return null;
        }

        try
        {
            Texture2D texture = this.helper.ModContent.Load<Texture2D>(relativePath);
            if (texture.Width != expectedWidth || texture.Height != expectedHeight)
            {
                this.monitor?.Log(
                    $"Ignoring station visual asset '{relativePath}': expected {expectedWidth}x{expectedHeight}, got {texture.Width}x{texture.Height}.",
                    LogLevel.Warn
                );
                return null;
            }

            return texture;
        }
        catch (Exception ex)
        {
            this.monitor?.Log(
                $"Couldn't load station visual asset '{relativePath}': {ex.Message}",
                LogLevel.Warn
            );
            return null;
        }
    }

    private Texture2D? GetSelectedTexture(
        Texture2D? source,
        IReadOnlyDictionary<string, Texture2D> variants,
        string? requestedStyle)
    {
        if (source is null)
            return null;

        string style = ModConfig.NormalizeStationVisualStyle(requestedStyle);
        if (style.Equals(ModConfig.StationVisualLegacyCurrent, StringComparison.OrdinalIgnoreCase))
            return source;

        if (variants.TryGetValue(style, out Texture2D? texture))
            return texture;

        this.monitor?.Log(
            $"Station visual style '{style}' isn't available for this asset; using the current sprite instead.",
            LogLevel.Trace
        );
        return source;
    }

    private static int NormalizeDirection(int direction)
    {
        int normalized = direction % 4;
        return normalized < 0 ? normalized + 4 : normalized;
    }
}
