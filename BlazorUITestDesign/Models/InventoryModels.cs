namespace BlazorUITestDesign.Models;

// Shapes of USP_INVENTORY_DASHBOARD's result sets (Inv. made-up data or Origin. copies; see db/USP_INVENTORY_DASHBOARD.sql).
// Property names match the SP's column names, so Dapper maps them by name.
// Result set 8 (weight issues per product) is not used: the dashboard stays at pallet level.

public sealed class InventoryDashboard : IApiLoadInfo
{
    public InventorySummary Summary { get; set; } = new();
    public List<ChamberOccupancy> ByChamber { get; set; } = [];
    public List<LevelOccupancy> ByLevel { get; set; } = [];
    public List<ExpiryBucketRow> ExpiryByClient { get; set; } = [];
    public List<InventoryTrendPoint> Trend { get; set; } = [];
    public List<LocationCell> LocationMap { get; set; } = [];
    public List<WeightStatusRow> WeightByClient { get; set; } = [];

    /// <summary>Time the database call took when the API ran the procedure.</summary>
    public int DbMilliseconds { get; set; }

    /// <summary>When the API ran the procedure (UTC); a cached answer keeps the original time.</summary>
    public DateTime LoadedAtUtc { get; set; }
}

/// <summary>Result set 1: one row of headline numbers.</summary>
public sealed class InventorySummary
{
    public DateTime SnapshotDate { get; set; }
    public int LocationsTotal { get; set; }
    public int LocationsOccupied { get; set; }
    public int RackTotal { get; set; }
    public int RackOccupied { get; set; }
    public int MezzanineTotal { get; set; }
    public int MezzanineOccupied { get; set; }
    public int Pallets { get; set; }
    public int Clients { get; set; }
    public int Products { get; set; }
    public int SerialRows { get; set; }
    public int SerialRowsWithoutPallet { get; set; }
    public int PalletsExpired { get; set; }
    public int PalletsExpiring30 { get; set; }
    public int PalletsOnHold { get; set; }
    public int SerialRowsOutsideMaster { get; set; }
    public int PalletsOutsideMaster { get; set; }
    public int PalletsInOtherLocations { get; set; }
    public int LocationsWithMixedClients { get; set; }
}

/// <summary>Result set 2: locations per kind (RACK / MEZZANINE), chamber and location type.</summary>
public sealed class ChamberOccupancy
{
    public string Kind { get; set; } = "";
    public string Chamber { get; set; } = "";
    public string? LocType { get; set; }
    public int LocationsTotal { get; set; }
    public int LocationsOccupied { get; set; }
}

/// <summary>Result set 3: locations per kind and level.</summary>
public sealed class LevelOccupancy
{
    public string Kind { get; set; } = "";
    public int LevelNo { get; set; }
    public int LocationsTotal { get; set; }
    public int LocationsOccupied { get; set; }
}

/// <summary>Result set 4: pallets per client and expiry bucket (EXPIRED, D0_7, D8_30, D31_90, D90_PLUS, NO_EXP).</summary>
public sealed class ExpiryBucketRow
{
    public string? ClientId { get; set; }
    public string Bucket { get; set; } = "";
    public int PalletLines { get; set; }
    public int Pallets { get; set; }
}

/// <summary>Result set 5: one point per snapshot date.</summary>
public sealed class InventoryTrendPoint
{
    public DateTime SnapshotDate { get; set; }
    public int LocationsTotal { get; set; }
    public int LocationsOccupied { get; set; }
    public int Pallets { get; set; }
    public int Clients { get; set; }
    public int SerialRows { get; set; }
}

/// <summary>Result set 6: one location of the requested chamber.</summary>
public sealed class LocationCell
{
    public string Loc { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Chamber { get; set; } = "";
    public string Aisle { get; set; } = "";
    public string Bay { get; set; } = "";
    public int LevelNo { get; set; }
    public int PositionNo { get; set; }
    public string? LocType { get; set; }
    public bool IsOccupied { get; set; }
    /// <summary>Client code, or "MIXED" when more than one client shares the location.</summary>
    public string? ClientId { get; set; }
    public int? ClientCount { get; set; }
    public int? Pallets { get; set; }
    public string? PalletID { get; set; }
    public DateTime? MinExp { get; set; }
    public int? DaysToExp { get; set; }
    public bool OnHold { get; set; }
    public int? SerialRows { get; set; }
}

/// <summary>Result set 7: pallets per client and weight status.</summary>
public sealed class WeightStatusRow
{
    public string? ClientId { get; set; }
    public string WeightStatus { get; set; } = "";
    public int PalletLines { get; set; }
    public int Pallets { get; set; }
    public decimal NetWt { get; set; }
}
