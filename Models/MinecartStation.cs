namespace MinecartNetwork.Models;

public sealed class MinecartStation
{
    public const string PlacementActive = "Active";
    public const string PlacementNeedsRelocation = "NeedsRelocation";
    public const string PlacementLocationMissing = "LocationMissing";

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Minecart";
    public string LocationName { get; set; } = "";
    public string Category { get; set; } = "Other";
    public bool UseAutomaticCategory { get; set; }

    public int TileX { get; set; }
    public int TileY { get; set; }
    public int FacingDirection { get; set; } = 0;

    public int? VisualTileX { get; set; }
    public int? VisualTileY { get; set; }

    // Direction from the tunnel through the cart toward the arrival tile.
    // 0 = up, 1 = right, 2 = down, 3 = left.
    // Down preserves the geometry used by stations created before alpha.9.
    public int StationDirection { get; set; } = 2;

    // Number of full track sections between the cart and the wall opening.
    public int TrackLength { get; set; }

    public bool HasTracks { get; set; } = true;
    public bool HasWallHole { get; set; }
    public bool IsEnabled { get; set; } = true;
    public long CreatedByPlayerId { get; set; }

    // Recovery state is persisted independently from IsEnabled so a map update can
    // temporarily remove a station from gameplay without deleting any player data.
    public string PlacementStatus { get; set; } = PlacementActive;

    // A compact snapshot of structural passability/building occupancy for the station
    // footprint. Visual/seasonal tile art isn't included, so cosmetic map changes don't
    // invalidate a station.
    public string? PlacementStructuralSignature { get; set; }

    // Farmhouse/cabin maps are replaced when the house is upgraded even when the
    // old coordinates still look passable to collision checks. Store the exact
    // upgrade level used when this station was placed so those layout replacements
    // can be detected reliably.
    public int? PlacementFarmhouseUpgradeLevel { get; set; }

    // Visual mode:
    // Default   -> use the three global GMCM styles.
    // Automatic -> choose a complete visual set from the station's region.
    // Custom    -> use the three component styles stored below.
    // This default keeps old saves fully compatible.
    public string VisualStyleMode { get; set; } = "Default";
    public string? MinecartVisualStyle { get; set; }
    public string? EntranceVisualStyle { get; set; }
    public string? TrackVisualStyle { get; set; }

    // Simple world clutter removed by this station and safe to reconstruct later.
    public List<RemovedWorldObject> ClearedObjects { get; set; } = new();

    public bool HasPhysicalMinecart => this.VisualTileX.HasValue && this.VisualTileY.HasValue;

    public bool IsPlacementActive => NormalizePlacementStatus(this.PlacementStatus) == PlacementActive;

    public bool IsOperational => this.IsEnabled && this.IsPlacementActive;

    public bool RequiresRelocation => this.HasPhysicalMinecart && !this.IsPlacementActive;

    public static string NormalizePlacementStatus(string? value)
    {
        if (string.Equals(value, PlacementNeedsRelocation, StringComparison.OrdinalIgnoreCase))
            return PlacementNeedsRelocation;
        if (string.Equals(value, PlacementLocationMissing, StringComparison.OrdinalIgnoreCase))
            return PlacementLocationMissing;
        return PlacementActive;
    }
}
