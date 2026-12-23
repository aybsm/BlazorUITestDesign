using System.Text.Json.Serialization;

namespace BlazorUITestDesign.Models;

/// <summary>A recipe from https://dummyjson.com/recipes (lists of ingredients and steps, used for the card view).</summary>
public class Recipe
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("ingredients")] public List<string> Ingredients { get; set; } = new();
    [JsonPropertyName("instructions")] public List<string> Instructions { get; set; } = new();
    [JsonPropertyName("prepTimeMinutes")] public int PrepTimeMinutes { get; set; }
    [JsonPropertyName("cookTimeMinutes")] public int CookTimeMinutes { get; set; }
    [JsonPropertyName("servings")] public int Servings { get; set; }
    [JsonPropertyName("difficulty")] public string Difficulty { get; set; } = "";
    [JsonPropertyName("cuisine")] public string Cuisine { get; set; } = "";
    [JsonPropertyName("caloriesPerServing")] public int CaloriesPerServing { get; set; }
    [JsonPropertyName("tags")] public List<string> Tags { get; set; } = new();
    [JsonPropertyName("image")] public string? Image { get; set; }
    [JsonPropertyName("rating")] public decimal Rating { get; set; }
    [JsonPropertyName("reviewCount")] public int ReviewCount { get; set; }
    [JsonPropertyName("mealType")] public List<string> MealType { get; set; } = new();

    [JsonIgnore] public int TotalMinutes => PrepTimeMinutes + CookTimeMinutes;
}
