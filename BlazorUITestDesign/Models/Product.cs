using System.Text.Json.Serialization;

namespace BlazorUITestDesign.Models;

/// <summary>A product as returned by https://dummyjson.com/products (only the columns the UI tests use).</summary>
public class Product
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "";
    [JsonPropertyName("brand")] public string? Brand { get; set; }
    [JsonPropertyName("sku")] public string? Sku { get; set; }
    [JsonPropertyName("price")] public decimal Price { get; set; }
    [JsonPropertyName("discountPercentage")] public decimal DiscountPercentage { get; set; }
    [JsonPropertyName("rating")] public decimal Rating { get; set; }
    [JsonPropertyName("stock")] public int Stock { get; set; }
    [JsonPropertyName("availabilityStatus")] public string? AvailabilityStatus { get; set; }
    [JsonPropertyName("thumbnail")] public string? Thumbnail { get; set; }
    [JsonPropertyName("minimumOrderQuantity")] public int MinimumOrderQuantity { get; set; }

    /// <summary>
    /// Stock compared with the minimum order (dummyjson's availabilityStatus looks at stock only):
    /// Short = cannot fill even one minimum order, Tight = fills one but less than two, Enough = two or more.
    /// </summary>
    [JsonIgnore]
    public StockLevel StockLevel =>
        Stock < MinimumOrderQuantity ? StockLevel.Short
        : Stock < 2 * MinimumOrderQuantity ? StockLevel.Tight
        : StockLevel.Enough;

    [JsonIgnore]
    public string StockTooltip => StockLevel switch
    {
        StockLevel.Short => $"Stock {Stock} < min order {MinimumOrderQuantity}: cannot fill one order",
        StockLevel.Tight => $"Stock {Stock} covers 1 min order of {MinimumOrderQuantity}, not 2",
        _ => $"Stock {Stock} covers at least 2 min orders of {MinimumOrderQuantity}",
    };

    public Product Clone() => (Product)MemberwiseClone();

    /// <summary>Copies every editable field from another product (used to undo an inline edit).</summary>
    public void CopyFrom(Product other)
    {
        Title = other.Title; Description = other.Description; Category = other.Category; Brand = other.Brand;
        Sku = other.Sku; Price = other.Price; DiscountPercentage = other.DiscountPercentage; Rating = other.Rating;
        Stock = other.Stock; AvailabilityStatus = other.AvailabilityStatus; Thumbnail = other.Thumbnail;
        MinimumOrderQuantity = other.MinimumOrderQuantity;
    }
}

public enum StockLevel { Short, Tight, Enough }
