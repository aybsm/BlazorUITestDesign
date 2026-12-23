using BlazorUITestDesign.Models;
using global::MudBlazor;

namespace BlazorUITestDesign.MudBlazor.Services;

/// <summary>Icons and colours for product cells, shared by the three Products pages.</summary>
public static class ProductLook
{
    // Stock compared with the minimum order (the rule itself lives in Product.StockLevel).
    public static string StockIcon(StockLevel level) => level switch
    {
        StockLevel.Short => Icons.Material.Filled.Block,
        StockLevel.Tight => Icons.Material.Filled.Warning,
        _ => Icons.Material.Filled.CheckCircle,
    };

    public static Color StockColor(StockLevel level) => level switch
    {
        StockLevel.Short => Color.Error,
        StockLevel.Tight => Color.Warning,
        _ => Color.Success,
    };

    public static string StockClass(StockLevel level) => "stock-" + level.ToString().ToLowerInvariant();

    public static Color StatusColor(string? status) => status switch
    {
        "In Stock" => Color.Success,
        "Low Stock" => Color.Warning,
        "Out of Stock" => Color.Error,
        _ => Color.Default,
    };
}
