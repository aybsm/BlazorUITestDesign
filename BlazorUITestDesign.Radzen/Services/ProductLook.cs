using BlazorUITestDesign.Models;
using global::Radzen;
using global::Radzen.Blazor;

namespace BlazorUITestDesign.Radzen.Services;

/// <summary>Icons and colours for product cells, shared by the three Products pages.</summary>
public static class ProductLook
{
    // Stock compared with the minimum order (the rule itself lives in Product.StockLevel).
    public static string StockIcon(StockLevel level) => level switch
    {
        StockLevel.Short => "block",
        StockLevel.Tight => "warning",
        _ => "check_circle",
    };

    public static string StockColor(StockLevel level) => level switch
    {
        StockLevel.Short => Colors.Danger,
        StockLevel.Tight => Colors.Warning,
        _ => Colors.Success,
    };

    public static string StockClass(StockLevel level) => "stock-" + level.ToString().ToLowerInvariant();

    public static string StatusColor(string? status) => status switch
    {
        "In Stock" => Colors.Success,
        "Low Stock" => Colors.Warning,
        "Out of Stock" => Colors.Danger,
        _ => Colors.Base500,
    };

    // Icon in front of a group header, by the grouped property.
    public static string GroupIcon(string? property) => property switch
    {
        nameof(Product.Category) => "category",
        nameof(Product.Brand) => "sell",
        nameof(Product.AvailabilityStatus) => "inventory_2",
        _ => "folder",
    };
}
