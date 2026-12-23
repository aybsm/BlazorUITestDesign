using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Services;

/// <summary>
/// Thin client for https://dummyjson.com (products, users, carts, recipes). Product and user paging,
/// sorting and search run on the server; carts and recipes are small and load in one call.
/// Writes (POST/PUT/DELETE) are simulated by dummyjson: they answer success but change nothing.
/// </summary>
public class DummyJsonClient
{
    public const string BaseUrl = "https://dummyjson.com/";

    private readonly HttpClient _http;

    public DummyJsonClient(HttpClient http)
    {
        _http = http;
    }

    private sealed class ProductsEnvelope
    {
        [JsonPropertyName("products")] public List<Product> Products { get; set; } = new();
        [JsonPropertyName("total")] public int Total { get; set; }
        [JsonPropertyName("skip")] public int Skip { get; set; }
        [JsonPropertyName("limit")] public int Limit { get; set; }
    }

    /// <param name="sortBy">dummyjson field name (e.g. "price"); null = server default order.</param>
    public async Task<PagedResult<Product>> GetProductsAsync(
        int skip, int limit, string? sortBy = null, bool descending = false, string? search = null,
        CancellationToken ct = default)
    {
        var path = string.IsNullOrWhiteSpace(search) ? "products" : "products/search";
        var query = new List<string> { $"limit={limit}", $"skip={skip}" };
        if (!string.IsNullOrWhiteSpace(search)) query.Add($"q={Uri.EscapeDataString(search.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) query.Add($"sortBy={Uri.EscapeDataString(sortBy)}&order={(descending ? "desc" : "asc")}");

        var env = await _http.GetFromJsonAsync<ProductsEnvelope>($"{BaseUrl}{path}?{string.Join("&", query)}", ct)
                  ?? new ProductsEnvelope();
        return new PagedResult<Product>(env.Products, env.Total, env.Skip, env.Limit);
    }

    /// <summary>All products in one call (limit=0), only the columns a client-side grid needs.</summary>
    public async Task<List<Product>> GetAllProductsAsync(CancellationToken ct = default)
    {
        var env = await _http.GetFromJsonAsync<ProductsEnvelope>(
            $"{BaseUrl}products?limit=0&select=title,category,brand,sku,price,discountPercentage,rating,stock,availabilityStatus,thumbnail,minimumOrderQuantity", ct);
        return env?.Products ?? new List<Product>();
    }

    public async Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken ct = default)
    {
        var list = await _http.GetFromJsonAsync<List<string>>($"{BaseUrl}products/category-list", ct);
        return list ?? new List<string>();
    }

    // ---- users, carts, recipes -------------------------------------------------------------

    // Users: only these columns are ever requested (the API also has fake password/ssn/bank/ip fields).
    private const string UserColumns = "firstName,lastName,age,gender,email,phone,image,role,birthDate,address,company";

    private sealed class UsersEnvelope
    {
        [JsonPropertyName("users")] public List<UserDetail> Users { get; set; } = new();
        [JsonPropertyName("total")] public int Total { get; set; }
        [JsonPropertyName("skip")] public int Skip { get; set; }
        [JsonPropertyName("limit")] public int Limit { get; set; }
    }

    private sealed class CartsEnvelope
    {
        [JsonPropertyName("carts")] public List<Cart> Carts { get; set; } = new();
    }

    private sealed class RecipesEnvelope
    {
        [JsonPropertyName("recipes")] public List<Recipe> Recipes { get; set; } = new();
    }

    /// <summary>One page of users; paging, sorting (top-level fields only) and search run on the server.</summary>
    public async Task<PagedResult<UserDetail>> GetUsersAsync(
        int skip, int limit, string? sortBy = null, bool descending = false, string? search = null,
        CancellationToken ct = default)
    {
        var path = string.IsNullOrWhiteSpace(search) ? "users" : "users/search";
        var query = new List<string> { $"limit={limit}", $"skip={skip}", $"select={UserColumns}" };
        if (!string.IsNullOrWhiteSpace(search)) query.Add($"q={Uri.EscapeDataString(search.Trim())}");
        if (!string.IsNullOrWhiteSpace(sortBy)) query.Add($"sortBy={Uri.EscapeDataString(sortBy)}&order={(descending ? "desc" : "asc")}");

        var env = await _http.GetFromJsonAsync<UsersEnvelope>($"{BaseUrl}{path}?{string.Join("&", query)}", ct)
                  ?? new UsersEnvelope();
        return new PagedResult<UserDetail>(env.Users, env.Total, env.Skip, env.Limit);
    }

    /// <summary>All carts (limit=0) with their product lines, and each cart's user name filled in.</summary>
    public async Task<List<Cart>> GetAllCartsAsync(CancellationToken ct = default)
    {
        var cartsTask = _http.GetFromJsonAsync<CartsEnvelope>($"{BaseUrl}carts?limit=0", ct);
        var usersTask = _http.GetFromJsonAsync<UsersEnvelope>($"{BaseUrl}users?limit=0&select=firstName,lastName", ct);
        await Task.WhenAll(cartsTask, usersTask);

        var names = (usersTask.Result?.Users ?? new()).ToDictionary(u => u.Id, u => u.FullName);
        var carts = cartsTask.Result?.Carts ?? new List<Cart>();
        foreach (var c in carts)
            c.UserName = names.TryGetValue(c.UserId, out var n) ? n : $"user #{c.UserId}";
        return carts;
    }

    /// <summary>All 50 recipes (limit=0).</summary>
    public async Task<List<Recipe>> GetAllRecipesAsync(CancellationToken ct = default)
    {
        var env = await _http.GetFromJsonAsync<RecipesEnvelope>($"{BaseUrl}recipes?limit=0", ct);
        return env?.Recipes ?? new List<Recipe>();
    }

    /// <summary>Simulated save: dummyjson echoes the product back but stores nothing.</summary>
    public async Task<Product> SaveAsync(Product product, CancellationToken ct = default)
    {
        var isNew = product.Id == 0;
        var url = isNew ? $"{BaseUrl}products/add" : $"{BaseUrl}products/{product.Id}";
        var response = isNew
            ? await _http.PostAsJsonAsync(url, product, ct)
            : await _http.PutAsJsonAsync(url, product, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Product>(ct) ?? product;
    }

    /// <summary>Simulated delete: dummyjson answers success but the row stays.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var response = await _http.DeleteAsync($"{BaseUrl}products/{id}", ct);
        response.EnsureSuccessStatusCode();
    }
}
