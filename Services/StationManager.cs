using Microsoft.Xna.Framework;
using MinecartNetwork.Models;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;

namespace MinecartNetwork.Services;

public sealed class StationManager
{
    private const string SaveKey = "minecart-network-data";

    private readonly IModHelper helper;
    private readonly IMonitor monitor;
    private readonly LocationRegionService regions;
    private readonly StationEnvironmentService environment;

    public MinecartSaveData Data { get; private set; } = new();
    public event Action? Changed;

    public StationManager(
        IModHelper helper,
        IMonitor monitor,
        LocationRegionService regions,
        StationEnvironmentService environment)
    {
        this.helper = helper;
        this.monitor = monitor;
        this.regions = regions;
        this.environment = environment;
    }

    public IReadOnlyList<MinecartStation> Stations => this.Data.Stations;

    public void Load()
    {
        if (!Context.IsMainPlayer)
        {
            this.Data = new MinecartSaveData();
            this.monitor.Log("Farmhand save-data sync is not implemented yet; custom stations are host-owned in this alpha.", LogLevel.Debug);
            return;
        }

        this.Data = this.helper.Data.ReadSaveData<MinecartSaveData>(SaveKey) ?? new MinecartSaveData();
        this.Data.Stations ??= new List<MinecartStation>();

        foreach (MinecartStation station in this.Data.Stations)
        {
            station.StationDirection = StationGeometry.NormalizeDirection(station.StationDirection);
            station.TrackLength = Math.Clamp(
                station.TrackLength,
                StationGeometry.MinTrackLength,
                StationGeometry.MaxTrackLength
            );
            station.ClearedObjects ??= new List<RemovedWorldObject>();
            station.PlacementStatus = MinecartStation.NormalizePlacementStatus(station.PlacementStatus);
        }

        this.monitor.Log($"Loaded {this.Data.Stations.Count} custom minecart station(s).", LogLevel.Debug);
        this.Changed?.Invoke();
    }

    public void Save()
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer)
            return;

        this.helper.Data.WriteSaveData(SaveKey, this.Data);
        this.monitor.Log($"Saved {this.Data.Stations.Count} custom minecart station(s).", LogLevel.Trace);
        this.Changed?.Invoke();
    }

    public MinecartStation AddAtPlayer(
        string name,
        string category,
        bool hasTracks = true,
        bool hasWallHole = false,
        bool useAutomaticCategory = false)
    {
        if (!Context.IsWorldReady)
            throw new InvalidOperationException("A save must be loaded before creating a station.");

        string locationName = Game1.currentLocation.NameOrUniqueName;
        int x = Game1.player.TilePoint.X;
        int y = Game1.player.TilePoint.Y;

        var station = new MinecartStation
        {
            Name = name.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "Other" : category.Trim(),
            UseAutomaticCategory = useAutomaticCategory,
            LocationName = locationName,
            TileX = x,
            TileY = y,
            FacingDirection = Game1.player.FacingDirection,
            HasTracks = hasTracks,
            HasWallHole = hasWallHole,
            CreatedByPlayerId = Game1.player.UniqueMultiplayerID,
            PlacementStatus = MinecartStation.PlacementActive
        };

        this.Data.Stations.Add(station);
        this.Save();
        return station;
    }

    public MinecartStation AddPlaced(
        string name,
        string category,
        string locationName,
        int cartTileX,
        int cartTileY,
        int warpTileX,
        int warpTileY,
        bool hasTracks,
        bool hasWallHole,
        bool useAutomaticCategory = false,
        int stationDirection = 2,
        int trackLength = 0)
    {
        if (!Context.IsWorldReady)
            throw new InvalidOperationException("A save must be loaded before creating a station.");

        stationDirection = StationGeometry.NormalizeDirection(stationDirection);
        trackLength = Math.Clamp(trackLength, StationGeometry.MinTrackLength, StationGeometry.MaxTrackLength);

        var station = new MinecartStation
        {
            Name = name.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "Other" : category.Trim(),
            UseAutomaticCategory = useAutomaticCategory,
            LocationName = locationName,
            TileX = warpTileX,
            TileY = warpTileY,
            FacingDirection = (stationDirection + 2) % 4,
            VisualTileX = cartTileX,
            VisualTileY = cartTileY,
            StationDirection = stationDirection,
            TrackLength = trackLength,
            HasTracks = hasTracks,
            HasWallHole = hasWallHole,
            CreatedByPlayerId = Game1.player.UniqueMultiplayerID,
            PlacementStatus = MinecartStation.PlacementActive
        };

        GameLocation? location = Game1.getLocationFromName(locationName);
        if (location is not null)
        {
            station.ClearedObjects = this.environment.Prepare(
                location,
                StationGeometry.GetConstructionTiles(
                    cartTileX,
                    cartTileY,
                    stationDirection,
                    trackLength,
                    hasTracks,
                    hasWallHole
                )
            );
            station.PlacementStructuralSignature = this.CaptureStructuralSignature(location, station);
            station.PlacementFarmhouseUpgradeLevel = GetFarmhouseUpgradeLevel(location);
        }

        this.Data.Stations.Add(station);
        this.Save();
        return station;
    }

    public bool UpdateName(string id, string name)
    {
        MinecartStation? station = this.GetById(id);
        if (station is null || string.IsNullOrWhiteSpace(name))
            return false;

        station.Name = name.Trim();
        this.Save();
        return true;
    }

    public bool SetManualCategory(string id, string category)
    {
        MinecartStation? station = this.GetById(id);
        if (station is null || string.IsNullOrWhiteSpace(category))
            return false;

        station.Category = category.Trim();
        station.UseAutomaticCategory = false;
        this.Save();
        return true;
    }

    public bool UpdateDetails(string id, string name, string category)
    {
        MinecartStation? station = this.GetById(id);
        if (station is null)
            return false;

        if (!string.IsNullOrWhiteSpace(name))
            station.Name = name.Trim();
        station.Category = string.IsNullOrWhiteSpace(category) ? "Other" : category.Trim();
        station.UseAutomaticCategory = false;
        this.Save();
        return true;
    }

    public bool SetAutomaticCategory(string id, bool enabled)
    {
        MinecartStation? station = this.GetById(id);
        if (station is null)
            return false;

        if (!enabled && station.UseAutomaticCategory)
            station.Category = this.regions.GetStationCategory(station);

        station.UseAutomaticCategory = enabled;
        this.Save();
        return true;
    }

    public bool MovePlaced(
        string id,
        string locationName,
        int cartTileX,
        int cartTileY,
        int warpTileX,
        int warpTileY,
        bool hasTracks,
        bool hasWallHole,
        int stationDirection,
        int trackLength)
    {
        MinecartStation? station = this.GetById(id);
        if (station is null || !station.HasPhysicalMinecart)
            return false;

        GameLocation? destination = Game1.getLocationFromName(locationName);
        if (destination is null)
            return false;

        if (!this.environment.Restore(station, out string? restoreError))
        {
            this.monitor.Log(
                restoreError ?? $"Couldn't safely restore the old environment for station '{station.Name}'.",
                LogLevel.Warn
            );
            return false;
        }

        stationDirection = StationGeometry.NormalizeDirection(stationDirection);
        trackLength = Math.Clamp(trackLength, StationGeometry.MinTrackLength, StationGeometry.MaxTrackLength);

        station.LocationName = locationName;
        station.VisualTileX = cartTileX;
        station.VisualTileY = cartTileY;
        station.TileX = warpTileX;
        station.TileY = warpTileY;
        station.FacingDirection = (stationDirection + 2) % 4;
        station.StationDirection = stationDirection;
        station.TrackLength = trackLength;
        station.HasTracks = hasTracks;
        station.HasWallHole = hasWallHole;
        station.ClearedObjects = this.environment.Prepare(
            destination,
            StationGeometry.GetConstructionTiles(
                cartTileX,
                cartTileY,
                stationDirection,
                trackLength,
                hasTracks,
                hasWallHole
            )
        );
        station.PlacementStatus = MinecartStation.PlacementActive;
        station.PlacementStructuralSignature = this.CaptureStructuralSignature(destination, station);
        station.PlacementFarmhouseUpgradeLevel = GetFarmhouseUpgradeLevel(destination);
        this.Save();
        return true;
    }

    public bool RecoverPlaced(
        string id,
        string locationName,
        int cartTileX,
        int cartTileY,
        int warpTileX,
        int warpTileY,
        bool hasTracks,
        bool hasWallHole,
        int stationDirection,
        int trackLength)
    {
        MinecartStation? station = this.GetById(id);
        if (station is null || !station.HasPhysicalMinecart)
            return false;

        GameLocation? destination = Game1.getLocationFromName(locationName);
        if (destination is null)
            return false;

        stationDirection = StationGeometry.NormalizeDirection(stationDirection);
        trackLength = Math.Clamp(trackLength, StationGeometry.MinTrackLength, StationGeometry.MaxTrackLength);

        // A recovery move follows a map replacement/upgrade. Old cleared-object snapshots
        // belong to the previous map state and must never block or overwrite the new layout.
        if (station.ClearedObjects.Count > 0)
        {
            this.monitor.Log(
                $"Discarding {station.ClearedObjects.Count} stale cleared-object snapshot(s) while recovering station '{station.Name}'.",
                LogLevel.Debug
            );
            station.ClearedObjects.Clear();
        }

        station.LocationName = locationName;
        station.VisualTileX = cartTileX;
        station.VisualTileY = cartTileY;
        station.TileX = warpTileX;
        station.TileY = warpTileY;
        station.FacingDirection = (stationDirection + 2) % 4;
        station.StationDirection = stationDirection;
        station.TrackLength = trackLength;
        station.HasTracks = hasTracks;
        station.HasWallHole = hasWallHole;
        station.ClearedObjects = this.environment.Prepare(
            destination,
            StationGeometry.GetConstructionTiles(
                cartTileX,
                cartTileY,
                stationDirection,
                trackLength,
                hasTracks,
                hasWallHole
            )
        );
        station.PlacementStatus = MinecartStation.PlacementActive;
        station.PlacementStructuralSignature = this.CaptureStructuralSignature(destination, station);
        station.PlacementFarmhouseUpgradeLevel = GetFarmhouseUpgradeLevel(destination);
        this.Save();
        return true;
    }

    public IReadOnlyList<MinecartStation> RevalidatePlacements()
    {
        if (!Context.IsWorldReady || !Context.IsMainPlayer)
            return Array.Empty<MinecartStation>();

        var newlyInvalid = new List<MinecartStation>();
        bool changed = false;

        foreach (MinecartStation station in this.Data.Stations)
        {
            station.PlacementStatus = MinecartStation.NormalizePlacementStatus(station.PlacementStatus);

            if (!station.HasPhysicalMinecart)
                continue;

            string? currentSignature;
            string nextStatus = this.GetPlacementStatus(station, out currentSignature);

            GameLocation? currentLocation = Game1.getLocationFromName(station.LocationName);
            if (nextStatus == MinecartStation.PlacementActive
                && currentLocation is FarmHouse currentFarmHouse
                && !station.PlacementFarmhouseUpgradeLevel.HasValue)
            {
                // Legacy stations created before alpha.20 have no farmhouse layout baseline.
                // Level 0 is safe to adopt. Upgraded houses are deliberately *not* adopted
                // automatically because the station may have been swallowed by the upgrade.
                station.PlacementFarmhouseUpgradeLevel = currentFarmHouse.upgradeLevel;
                changed = true;
            }

            if (string.IsNullOrWhiteSpace(station.PlacementStructuralSignature)
                && !string.IsNullOrWhiteSpace(currentSignature)
                && nextStatus == MinecartStation.PlacementActive)
            {
                // Older saves have no baseline. Adopt the first structurally valid map state
                // without forcing players to rebuild existing stations.
                station.PlacementStructuralSignature = currentSignature;
                changed = true;
            }

            if (station.PlacementStatus == nextStatus)
                continue;

            bool becameInvalid = nextStatus != MinecartStation.PlacementActive;
            station.PlacementStatus = nextStatus;
            changed = true;

            if (becameInvalid)
                newlyInvalid.Add(station);

            this.monitor.Log(
                $"Station '{station.Name}' recovery state changed to {nextStatus}.",
                becameInvalid ? LogLevel.Warn : LogLevel.Info
            );
        }

        if (changed)
            this.Save();

        return newlyInvalid;
    }

    private string GetPlacementStatus(MinecartStation station, out string? currentSignature)
    {
        currentSignature = null;

        GameLocation? location = Game1.getLocationFromName(station.LocationName);
        if (location is null)
            return MinecartStation.PlacementLocationMissing;

        try
        {
            if (location is FarmHouse farmHouse)
            {
                int currentUpgradeLevel = farmHouse.upgradeLevel;

                if (station.PlacementFarmhouseUpgradeLevel.HasValue)
                {
                    if (station.PlacementFarmhouseUpgradeLevel.Value != currentUpgradeLevel)
                        return MinecartStation.PlacementNeedsRelocation;
                }
                else if (currentUpgradeLevel > 0)
                {
                    // We can't prove which farmhouse layout a legacy station belonged to.
                    // If the house is already upgraded, fail safe and let the player
                    // reposition the station for free instead of silently losing access.
                    return MinecartStation.PlacementNeedsRelocation;
                }
            }

            if (!this.IsStructurallyValid(location, station))
                return MinecartStation.PlacementNeedsRelocation;

            currentSignature = this.CaptureStructuralSignature(location, station);

            if (!string.IsNullOrWhiteSpace(station.PlacementStructuralSignature)
                && !string.Equals(
                    station.PlacementStructuralSignature,
                    currentSignature,
                    StringComparison.Ordinal))
            {
                return MinecartStation.PlacementNeedsRelocation;
            }

            return MinecartStation.PlacementActive;
        }
        catch (Exception ex)
        {
            this.monitor.Log(
                $"Failed validating station '{station.Name}' after a map change: {ex.Message}",
                LogLevel.Warn
            );
            return MinecartStation.PlacementNeedsRelocation;
        }
    }

    private bool IsStructurallyValid(GameLocation location, MinecartStation station)
    {
        if (!station.HasPhysicalMinecart || location.Map.Layers.Count == 0)
            return false;

        IReadOnlyList<Point> constructionTiles = StationGeometry.GetConstructionTiles(
            station.VisualTileX!.Value,
            station.VisualTileY!.Value,
            station.StationDirection,
            station.TrackLength,
            station.HasTracks,
            station.HasWallHole
        );
        Point arrivalTile = StationGeometry.GetArrivalTile(
            station.VisualTileX.Value,
            station.VisualTileY.Value,
            station.StationDirection
        );

        int width = location.Map.Layers[0].LayerWidth;
        int height = location.Map.Layers[0].LayerHeight;

        foreach (Point tile in constructionTiles.Append(arrivalTile))
        {
            if (tile.X < 0 || tile.Y < 0 || tile.X >= width || tile.Y >= height)
                return false;
        }

        Vector2 arrival = new(arrivalTile.X, arrivalTile.Y);
        return !location.IsTileOccupiedBy(
                arrival,
                CollisionMask.Buildings,
                ignorePassables: CollisionMask.Flooring)
            && location.isTilePassable(
                new xTile.Dimensions.Location(arrivalTile.X, arrivalTile.Y),
                Game1.viewport);
    }

    private static int? GetFarmhouseUpgradeLevel(GameLocation location)
        => location is FarmHouse farmHouse ? farmHouse.upgradeLevel : null;

    private string CaptureStructuralSignature(GameLocation location, MinecartStation station)
    {
        IReadOnlyList<Point> constructionTiles = StationGeometry.GetConstructionTiles(
            station.VisualTileX!.Value,
            station.VisualTileY!.Value,
            station.StationDirection,
            station.TrackLength,
            station.HasTracks,
            station.HasWallHole
        );
        Point arrivalTile = StationGeometry.GetArrivalTile(
            station.VisualTileX.Value,
            station.VisualTileY.Value,
            station.StationDirection
        );

        int width = location.Map.Layers.Count > 0 ? location.Map.Layers[0].LayerWidth : 0;
        int height = location.Map.Layers.Count > 0 ? location.Map.Layers[0].LayerHeight : 0;
        var parts = new List<string> { $"{width}x{height}" };

        foreach (Point tile in constructionTiles.Append(arrivalTile))
        {
            bool inBounds = tile.X >= 0 && tile.Y >= 0 && tile.X < width && tile.Y < height;
            bool passable = inBounds && location.isTilePassable(
                new xTile.Dimensions.Location(tile.X, tile.Y),
                Game1.viewport);
            bool building = inBounds && location.IsTileOccupiedBy(
                new Vector2(tile.X, tile.Y),
                CollisionMask.Buildings,
                ignorePassables: CollisionMask.Flooring);

            parts.Add($"{tile.X},{tile.Y}:{(passable ? 1 : 0)}{(building ? 1 : 0)}");
        }

        return string.Join("|", parts);
    }

    public IReadOnlyList<MinecartStation> FindMatches(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Array.Empty<MinecartStation>();

        string value = query.Trim();

        return this.Data.Stations
            .Where(station =>
            {
                string category = this.regions.GetStationCategory(station);
                return station.Id.Equals(value, StringComparison.OrdinalIgnoreCase)
                    || (value.Length >= 4 && station.Id.StartsWith(value, StringComparison.OrdinalIgnoreCase))
                    || station.Name.Equals(value, StringComparison.OrdinalIgnoreCase)
                    || $"{category} {station.Name}".Equals(value, StringComparison.OrdinalIgnoreCase)
                    || $"{station.Name} {category}".Equals(value, StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
    }

    public MinecartStation? Find(string idOrName)
    {
        IReadOnlyList<MinecartStation> matches = this.FindMatches(idOrName);
        return matches.Count == 1 ? matches[0] : null;
    }

    public bool Remove(string idOrName)
    {
        MinecartStation? station = this.Find(idOrName);
        if (station is null)
            return false;

        if (!this.environment.Restore(station, out string? restoreError))
        {
            this.monitor.Log(
                restoreError ?? $"Couldn't safely restore the environment for station '{station.Name}'.",
                LogLevel.Warn
            );
            return false;
        }

        this.Data.Stations.Remove(station);
        this.Save();
        return true;
    }

    public void Clear()
    {
        this.Data = new MinecartSaveData();
        this.Changed?.Invoke();
    }

    private MinecartStation? GetById(string id)
    {
        return this.Data.Stations.FirstOrDefault(candidate =>
            candidate.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }
}
