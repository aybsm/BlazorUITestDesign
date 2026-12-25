namespace BlazorUITestDesign.Api.Features.Inventory;

/// <summary>
/// The "Inventory" section: which dashboard procedure the API runs.
/// Both procedures return the same result sets (db/USP_INVENTORY_DASHBOARD.sql, db/fake/USP_INVENTORY_DASHBOARD_FAKE.sql).
/// </summary>
public sealed class InventoryOptions
{
    public const string Section = "Inventory";

    /// <summary>The made-up data (schemas Inv and Mst). The default: safe to show in screenshots.</summary>
    public const string FakeProcedure = "Inv.USP_INVENTORY_DASHBOARD";

    /// <summary>The copies of production data (schema Origin): reference only, real client names.</summary>
    public const string OriginProcedure = "Origin.USP_INVENTORY_DASHBOARD";

    public string Procedure { get; set; } = FakeProcedure;

    /// <summary>Only the two known procedures are accepted, so configuration cannot point the API at anything else.</summary>
    public bool IsKnownProcedure() => Procedure is FakeProcedure or OriginProcedure;
}
