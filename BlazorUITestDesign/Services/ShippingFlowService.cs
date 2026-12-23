using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Services;

/// <summary>
/// Builds the "shipping flow" Sankey: units shipped from product category to the buyer's state to the buyer's city.
/// Both UI projects use this, so their numbers match. All dummyjson users live in the United States.
/// To keep the chart readable: top 5 categories, top 6 states, top 2 cities per kept state; the rest is grouped.
/// </summary>
public class ShippingFlowService
{
    public const int TopCategories = 5;
    public const int TopStates = 6;
    public const int TopCitiesPerState = 2;

    public const string OtherCategories = "other categories";
    public const string OtherStates = "other states";
    public const string OtherCities = "other cities";

    private readonly HttpClient _http;
    private ShippingFlowResult? _cached;

    public ShippingFlowService(HttpClient http) => _http = http;

    private sealed class CartsEnvelope { [JsonPropertyName("carts")] public List<CartRow> Carts { get; set; } = new(); }
    private sealed class CartRow
    {
        [JsonPropertyName("userId")] public int UserId { get; set; }
        [JsonPropertyName("products")] public List<LineRow> Products { get; set; } = new();
    }
    private sealed class LineRow
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("quantity")] public int Quantity { get; set; }
    }
    private sealed class ProductsEnvelope { [JsonPropertyName("products")] public List<ProductRow> Products { get; set; } = new(); }
    private sealed class ProductRow
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("category")] public string Category { get; set; } = "";
    }
    private sealed class UsersEnvelope { [JsonPropertyName("users")] public List<UserRow> Users { get; set; } = new(); }
    private sealed class UserRow
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("address")] public AddressRow Address { get; set; } = new();
    }
    private sealed class AddressRow
    {
        [JsonPropertyName("city")] public string City { get; set; } = "";
        [JsonPropertyName("state")] public string State { get; set; } = "";
        [JsonPropertyName("stateCode")] public string StateCode { get; set; } = "";
    }

    public async Task<ShippingFlowResult> LoadAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        if (!forceRefresh && _cached is not null) return _cached;

        var sw = Stopwatch.StartNew();
        const string b = DummyJsonClient.BaseUrl;
        // users: only the address (the API also has fake password/ssn/bank fields; never download them).
        var cartsTask = _http.GetFromJsonAsync<CartsEnvelope>($"{b}carts?limit=0&select=userId,products", ct);
        var productsTask = _http.GetFromJsonAsync<ProductsEnvelope>($"{b}products?limit=0&select=category", ct);
        var usersTask = _http.GetFromJsonAsync<UsersEnvelope>($"{b}users?limit=0&select=address", ct);
        await Task.WhenAll(cartsTask, productsTask, usersTask);

        var carts = cartsTask.Result?.Carts ?? new();
        var categoryById = (productsTask.Result?.Products ?? new()).ToDictionary(p => p.Id, p => p.Category);
        var addressById = (usersTask.Result?.Users ?? new()).ToDictionary(u => u.Id, u => u.Address);

        var result = Build(carts, categoryById, addressById, sw);
        _cached = result;
        return result;
    }

    private readonly record struct Line(string Category, string State, string City, int Units);

    private static ShippingFlowResult Build(List<CartRow> carts, Dictionary<int, string> categoryById,
        Dictionary<int, AddressRow> addressById, Stopwatch sw)
    {
        var lines = carts.SelectMany(c => c.Products.Select(l =>
        {
            addressById.TryGetValue(c.UserId, out var a);
            var state = string.IsNullOrEmpty(a?.State) ? "(unknown state)" : a.State;
            var city = string.IsNullOrEmpty(a?.City) ? "(unknown city)" : $"{a.City}, {a.StateCode}";
            return new Line(categoryById.TryGetValue(l.Id, out var cat) ? cat : "(unknown)", state, city, l.Quantity);
        })).ToList();

        var keepCategories = Top(lines.GroupBy(l => l.Category), TopCategories);
        var keepStates = Top(lines.GroupBy(l => l.State), TopStates);
        // Top cities inside each kept state; a city node always belongs to one state because its name carries the state code.
        var keepCities = lines.Where(l => keepStates.Contains(l.State))
            .GroupBy(l => l.State)
            .SelectMany(g => Top(g.GroupBy(l => l.City), TopCitiesPerState))
            .ToHashSet();

        var shaped = lines.Select(l => new Line(
            keepCategories.Contains(l.Category) ? l.Category : OtherCategories,
            keepStates.Contains(l.State) ? l.State : OtherStates,
            keepCities.Contains(l.City) ? l.City : OtherCities,
            l.Units)).ToList();

        var categoryToState = shaped.GroupBy(l => (l.Category, l.State))
            .Select(g => new SankeyFlow(g.Key.Category, g.Key.State, g.Sum(l => l.Units)))
            .OrderByDescending(f => f.Value);
        var stateToCity = shaped.GroupBy(l => (l.State, l.City))
            .Select(g => new SankeyFlow(g.Key.State, g.Key.City, g.Sum(l => l.Units)))
            .OrderByDescending(f => f.Value);

        // Table: kept states with their kept cities, then the grouped rest; largest first.
        var rows = shaped.GroupBy(l => (l.State, l.City))
            .Select(g => new ShippingRow(g.Key.State, g.Key.City, g.Sum(l => l.Units)))
            .OrderBy(r => r.State == OtherStates ? 1 : 0)
            .ThenByDescending(r => shaped.Where(l => l.State == r.State).Sum(l => l.Units))
            .ThenBy(r => r.City == OtherCities ? 1 : 0)
            .ThenByDescending(r => r.Units)
            .ToList();

        return new ShippingFlowResult
        {
            Flows = categoryToState.Concat(stateToCity).ToList(),
            Rows = rows,
            TotalUnits = lines.Sum(l => l.Units),
            Lines = lines.Count,
            Carts = carts.Count,
            States = lines.Select(l => l.State).Distinct().Count(),
            Cities = lines.Select(l => l.City).Distinct().Count(),
            Milliseconds = sw.ElapsedMilliseconds,
        };
    }

    // The keys of the groups with the most units (ties broken by name so the result is stable).
    private static HashSet<string> Top(IEnumerable<IGrouping<string, Line>> groups, int count) =>
        groups.Select(g => (g.Key, Units: g.Sum(x => x.Units)))
            .OrderByDescending(x => x.Units).ThenBy(x => x.Key)
            .Take(count).Select(x => x.Key).ToHashSet();
}
