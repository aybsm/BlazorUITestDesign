using System.Text.Json.Serialization;

namespace BlazorUITestDesign.Models;

/// <summary>A cart from https://dummyjson.com/carts with its product lines (used for the nested grid).</summary>
public class Cart
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("products")] public List<CartProduct> Products { get; set; } = new();
    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("discountedTotal")] public decimal DiscountedTotal { get; set; }
    [JsonPropertyName("userId")] public int UserId { get; set; }
    [JsonPropertyName("totalProducts")] public int TotalProducts { get; set; }
    [JsonPropertyName("totalQuantity")] public int TotalQuantity { get; set; }

    /// <summary>Filled in on the client from the users endpoint (carts only carry userId).</summary>
    [JsonIgnore] public string UserName { get; set; } = "";

    [JsonIgnore] public decimal Saved => Total - DiscountedTotal;
    [JsonIgnore] public decimal SavedPercent => Total == 0 ? 0 : Math.Round(Saved / Total * 100, 2);
}

public class CartProduct
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("price")] public decimal Price { get; set; }
    [JsonPropertyName("quantity")] public int Quantity { get; set; }
    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("discountPercentage")] public decimal DiscountPercentage { get; set; }
    [JsonPropertyName("discountedTotal")] public decimal DiscountedTotal { get; set; }
    [JsonPropertyName("thumbnail")] public string? Thumbnail { get; set; }
}
