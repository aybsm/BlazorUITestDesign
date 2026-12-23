using System.Text.Json.Serialization;

namespace BlazorUITestDesign.Models;

// ---- Raw rows from dummyjson (only the columns the dashboard needs; requested with select=) ----

public class CartLite
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("total")] public decimal Total { get; set; }
    [JsonPropertyName("discountedTotal")] public decimal DiscountedTotal { get; set; }
    [JsonPropertyName("totalProducts")] public int TotalProducts { get; set; }
    [JsonPropertyName("totalQuantity")] public int TotalQuantity { get; set; }
    [JsonPropertyName("userId")] public int UserId { get; set; }
    [JsonPropertyName("products")] public List<CartLineLite> Products { get; set; } = new();
}

/// <summary>One product line of a cart (only what the spending Sankey needs).</summary>
public class CartLineLite
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("discountedTotal")] public decimal DiscountedTotal { get; set; }
}

public class UserLite
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("firstName")] public string FirstName { get; set; } = "";
    [JsonPropertyName("lastName")] public string LastName { get; set; } = "";
    [JsonPropertyName("age")] public int Age { get; set; }
    [JsonPropertyName("gender")] public string Gender { get; set; } = "";
    [JsonPropertyName("role")] public string Role { get; set; } = "";
    [JsonPropertyName("image")] public string? Image { get; set; }
    public string FullName => $"{FirstName} {LastName}";
}

public class RecipeLite
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("cuisine")] public string Cuisine { get; set; } = "";
    [JsonPropertyName("difficulty")] public string Difficulty { get; set; } = "";
    [JsonPropertyName("rating")] public double Rating { get; set; }
    [JsonPropertyName("caloriesPerServing")] public int CaloriesPerServing { get; set; }
    [JsonPropertyName("prepTimeMinutes")] public int PrepTimeMinutes { get; set; }
    [JsonPropertyName("cookTimeMinutes")] public int CookTimeMinutes { get; set; }
}

public class PostReactions
{
    [JsonPropertyName("likes")] public int Likes { get; set; }
    [JsonPropertyName("dislikes")] public int Dislikes { get; set; }
}

public class PostLite
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("views")] public int Views { get; set; }
    [JsonPropertyName("reactions")] public PostReactions Reactions { get; set; } = new();
}

public class TodoLite
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("completed")] public bool Completed { get; set; }
    [JsonPropertyName("userId")] public int UserId { get; set; }
}

// ---- Shapes the charts and tables bind to ----

/// <summary>One bar / slice: a label and a value. Property names are used by Radzen series bindings.</summary>
public record LabelValue(string Label, double Value);

/// <summary>Two values per label (e.g. a stacked or paired series).</summary>
public record LabelPair(string Label, double First, double Second);

/// <summary>One Sankey link: money flowing from Source to Target. Node names must be unique across both columns.</summary>
public record SankeyFlow(string Source, string Target, double Value);

public record CategoryStat(string Category, int Count, double AvgPrice, int Stock, double InventoryValue, double AvgRating);

public record TopCustomer(string Name, string? Image, int Orders, double Spent);

public record EndpointTiming(string Endpoint, int Rows, long Milliseconds, string? Error);

/// <summary>Everything downloaded once; the dashboard view is recomputed from this when a filter changes.</summary>
public class DashboardRaw
{
    public List<Product> Products { get; init; } = new();
    public List<CartLite> Carts { get; init; } = new();
    public List<UserLite> Users { get; init; } = new();
    public List<RecipeLite> Recipes { get; init; } = new();
    public List<PostLite> Posts { get; init; } = new();
    public List<TodoLite> Todos { get; init; } = new();
    public List<EndpointTiming> Timings { get; init; } = new();
    /// <summary>Wall time for all requests together (they run in parallel).</summary>
    public long TotalMilliseconds { get; init; }
}

/// <summary>Filter for the product-based widgets. Carts, users, recipes, posts and todos are not filtered.</summary>
public class DashboardFilter
{
    public IReadOnlyCollection<string> Categories { get; set; } = Array.Empty<string>();
    public double MinRating { get; set; }
}

/// <summary>All numbers the dashboard shows, computed from <see cref="DashboardRaw"/> and a filter.</summary>
public class DashboardView
{
    // Product KPIs (filtered)
    public int ProductCount { get; init; }
    public int TotalStock { get; init; }
    public double InventoryValue { get; init; }
    public double AvgRating { get; init; }
    public int LowStockCount { get; init; }

    // Order / user KPIs (not filtered)
    public int OrderCount { get; init; }
    public double Revenue { get; init; }
    public double DiscountGiven { get; init; }
    public double AvgOrderValue { get; init; }
    public int UserCount { get; init; }
    public double TodoDonePercent { get; init; }
    public int TodoDone { get; init; }
    public int TodoTotal { get; init; }

    // Charts
    public List<LabelValue> InventoryByCategory { get; init; } = new();
    public List<LabelValue> RatingByCategory { get; init; } = new();
    public List<LabelValue> StockStatus { get; init; } = new();
    public List<LabelPair> RevenueByCartBatch { get; init; } = new();
    public List<LabelValue> OrderValueBuckets { get; init; } = new();
    public List<LabelValue> UsersByGender { get; init; } = new();
    public List<LabelValue> UsersByAge { get; init; } = new();
    public List<LabelValue> UsersByRole { get; init; } = new();
    public List<LabelPair> RecipesByCuisine { get; init; } = new(); // First = Easy, Second = Medium
    public List<SankeyFlow> SpendingFlow { get; init; } = new();    // buyer gender -> product category, after discount (all carts)
    public double SpendingFlowTotal { get; init; }

    // Tables
    public List<CategoryStat> Categories { get; init; } = new();
    public List<Product> LowStock { get; init; } = new();
    public List<Product> TopRated { get; init; } = new();
    public List<TopCustomer> TopCustomers { get; init; } = new();
    public List<PostLite> TopPosts { get; init; } = new();
}
