namespace BlazorUITestDesign.Models;

/// <summary>One state -> city row of the shipping table (units = product quantity in the carts).</summary>
public record ShippingRow(string State, string City, int Units);

/// <summary>
/// Units shipped from product category to the buyer's state to the buyer's city, ready for a 3-column Sankey.
/// Node names are unique across the three columns (cities are written "City, ST").
/// </summary>
public class ShippingFlowResult
{
    public List<SankeyFlow> Flows { get; init; } = new();
    public List<ShippingRow> Rows { get; init; } = new();
    public int TotalUnits { get; init; }
    public int Lines { get; init; }
    public int Carts { get; init; }
    public int States { get; init; }
    public int Cities { get; init; }
    public long Milliseconds { get; init; }
}
