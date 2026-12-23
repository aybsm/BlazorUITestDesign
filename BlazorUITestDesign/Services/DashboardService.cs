using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Services;

/// <summary>
/// Loads six dummyjson endpoints in parallel (limit=0 = all rows, select= = only needed columns)
/// and turns them into the numbers the dashboard shows. Both UI projects use this, so their numbers match.
/// </summary>
public class DashboardService
{
    private readonly HttpClient _http;

    public DashboardService(HttpClient http)
    {
        _http = http;
    }

    // Last good load. The service lives as long as the browser tab (scoped = one per app in WASM),
    // so revisiting Home reuses it instead of fetching 6 endpoints again.
    private DashboardRaw? _cached;

    /// <summary>Returns the cached data when there is one, unless <paramref name="forceRefresh"/> is set (the Reload button).</summary>
    public async Task<DashboardRaw> LoadAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        if (!forceRefresh && _cached is not null) return _cached;

        var raw = await FetchAllAsync(ct);
        // Do not keep a load where an endpoint failed: the next visit should try again.
        _cached = raw.Timings.All(t => t.Error is null) ? raw : null;
        return raw;
    }

    private async Task<DashboardRaw> FetchAllAsync(CancellationToken ct)
    {
        var total = Stopwatch.StartNew();
        const string b = DummyJsonClient.BaseUrl;

        // users: select only harmless columns (the API also has fake password/ssn/bank fields; never download them).
        var products = FetchListAsync<Product>($"{b}products?limit=0&select=title,category,price,stock,rating,brand,thumbnail,discountPercentage", "products", ct);
        var carts = FetchListAsync<CartLite>($"{b}carts?limit=0&select=total,discountedTotal,totalProducts,totalQuantity,userId,products", "carts", ct);
        var users = FetchListAsync<UserLite>($"{b}users?limit=0&select=firstName,lastName,age,gender,role,image", "users", ct);
        var recipes = FetchListAsync<RecipeLite>($"{b}recipes?limit=0&select=name,cuisine,difficulty,rating,caloriesPerServing,prepTimeMinutes,cookTimeMinutes", "recipes", ct);
        var posts = FetchListAsync<PostLite>($"{b}posts?limit=0&select=title,views,reactions", "posts", ct);
        var todos = FetchListAsync<TodoLite>($"{b}todos?limit=0", "todos", ct);

        await Task.WhenAll(products, carts, users, recipes, posts, todos);
        total.Stop();

        return new DashboardRaw
        {
            Products = products.Result.Rows,
            Carts = carts.Result.Rows,
            Users = users.Result.Rows,
            Recipes = recipes.Result.Rows,
            Posts = posts.Result.Rows,
            Todos = todos.Result.Rows,
            Timings = new() { products.Result.Timing, carts.Result.Timing, users.Result.Timing, recipes.Result.Timing, posts.Result.Timing, todos.Result.Timing },
            TotalMilliseconds = total.ElapsedMilliseconds,
        };
    }

    private async Task<(List<T> Rows, EndpointTiming Timing)> FetchListAsync<T>(string url, string key, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var doc = await _http.GetFromJsonAsync<JsonDocument>(url, ct);
            var rows = doc is not null && doc.RootElement.TryGetProperty(key, out var arr)
                ? arr.Deserialize<List<T>>() ?? new List<T>()
                : new List<T>();
            return (rows, new EndpointTiming("/" + key, rows.Count, sw.ElapsedMilliseconds, null));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // One failing endpoint must not blank the whole dashboard: its widgets just show no data.
            return (new List<T>(), new EndpointTiming("/" + key, 0, sw.ElapsedMilliseconds, ex.Message));
        }
    }

    public static IReadOnlyList<string> CategoriesOf(DashboardRaw raw) =>
        raw.Products.Select(p => p.Category).Distinct().OrderBy(c => c).ToList();

    /// <summary>
    /// Cart spending (line totals after discount, all carts, not filtered) from buyer gender to product category.
    /// The 8 categories with the most spending keep their name, the rest become "other categories".
    /// A line whose product or user is unknown goes to "(unknown)" so the total still matches.
    /// </summary>
    private static List<SankeyFlow> SpendingFlow(DashboardRaw raw, Dictionary<int, UserLite> usersById)
    {
        const int topCategories = 8;
        var categoryById = raw.Products.ToDictionary(p => p.Id, p => p.Category);

        var lines = raw.Carts
            .SelectMany(c => c.Products.Select(l => (
                Gender: usersById.TryGetValue(c.UserId, out var u) && u.Gender.Length > 0 ? char.ToUpperInvariant(u.Gender[0]) + u.Gender[1..] : "(unknown)",
                Category: categoryById.TryGetValue(l.Id, out var cat) ? cat : "(unknown)",
                Value: (double)l.DiscountedTotal)))
            .ToList();

        var keep = lines.GroupBy(l => l.Category)
            .OrderByDescending(g => g.Sum(l => l.Value))
            .Take(topCategories)
            .Select(g => g.Key)
            .ToHashSet();

        return lines
            .GroupBy(l => (l.Gender, Category: keep.Contains(l.Category) ? l.Category : "other categories"))
            .Select(g => new SankeyFlow(g.Key.Gender, g.Key.Category, Math.Round(g.Sum(l => l.Value), 2)))
            .OrderBy(f => f.Source).ThenByDescending(f => f.Value)
            .ToList();
    }

    public static DashboardView Compute(DashboardRaw raw, DashboardFilter filter)
    {
        var products = raw.Products
            .Where(p => filter.Categories.Count == 0 || filter.Categories.Contains(p.Category))
            .Where(p => (double)p.Rating >= filter.MinRating)
            .ToList();

        var categories = products
            .GroupBy(p => p.Category)
            .Select(g => new CategoryStat(
                g.Key,
                g.Count(),
                Math.Round(g.Average(p => (double)p.Price), 2),
                g.Sum(p => p.Stock),
                Math.Round(g.Sum(p => (double)p.Price * p.Stock), 2),
                Math.Round(g.Average(p => (double)p.Rating), 2)))
            .OrderByDescending(c => c.InventoryValue)
            .ToList();

        var stockStatus = new List<LabelValue>
        {
            new("Out (0)", products.Count(p => p.Stock == 0)),
            new("Low (1-9)", products.Count(p => p.Stock is >= 1 and <= 9)),
            new("OK (10-49)", products.Count(p => p.Stock is >= 10 and <= 49)),
            new("High (50+)", products.Count(p => p.Stock >= 50)),
        };

        // Carts in id order, grouped by 20 so the line chart has readable labels.
        var cartsOrdered = raw.Carts.OrderBy(c => c.Id).ToList();
        var revenueByBatch = cartsOrdered
            .Select((c, i) => (c, i))
            .GroupBy(x => x.i / 20)
            .Select(g =>
            {
                var first = g.First().c.Id;
                var last = g.Last().c.Id;
                return new LabelPair($"#{first}-{last}", Math.Round(g.Sum(x => (double)x.c.Total), 0), Math.Round(g.Sum(x => (double)x.c.DiscountedTotal), 0));
            })
            .ToList();

        double[] edges = { 0, 500, 1000, 2500, 5000, 10000, double.MaxValue };
        string[] bucketNames = { "< 500", "500-999", "1k-2.4k", "2.5k-4.9k", "5k-9.9k", "10k+" };
        var orderBuckets = bucketNames
            .Select((name, i) => new LabelValue(name, raw.Carts.Count(c => (double)c.Total >= edges[i] && (double)c.Total < edges[i + 1])))
            .ToList();

        var usersById = raw.Users.ToDictionary(u => u.Id);
        var topCustomers = raw.Carts
            .GroupBy(c => c.UserId)
            .Select(g =>
            {
                usersById.TryGetValue(g.Key, out var u);
                return new TopCustomer(u?.FullName ?? $"User #{g.Key}", u?.Image, g.Count(), Math.Round(g.Sum(c => (double)c.DiscountedTotal), 2));
            })
            .OrderByDescending(t => t.Spent)
            .Take(5)
            .ToList();

        (string Name, int Min, int Max)[] ageBands = { ("< 25", 0, 24), ("25-34", 25, 34), ("35-44", 35, 44), ("45-54", 45, 54), ("55+", 55, 200) };

        var cuisines = raw.Recipes
            .GroupBy(r => r.Cuisine)
            .Select(g => new LabelPair(g.Key, g.Count(r => r.Difficulty == "Easy"), g.Count(r => r.Difficulty != "Easy")))
            .OrderByDescending(p => p.First + p.Second)
            .Take(10)
            .ToList();

        var spendingFlow = SpendingFlow(raw, usersById);

        var todoDone = raw.Todos.Count(t => t.Completed);
        var revenue = raw.Carts.Sum(c => (double)c.Total);
        var discounted = raw.Carts.Sum(c => (double)c.DiscountedTotal);

        return new DashboardView
        {
            ProductCount = products.Count,
            TotalStock = products.Sum(p => p.Stock),
            InventoryValue = Math.Round(products.Sum(p => (double)p.Price * p.Stock), 2),
            AvgRating = products.Count == 0 ? 0 : Math.Round(products.Average(p => (double)p.Rating), 2),
            LowStockCount = products.Count(p => p.Stock < 10),

            OrderCount = raw.Carts.Count,
            Revenue = Math.Round(revenue, 2),
            DiscountGiven = Math.Round(revenue - discounted, 2),
            AvgOrderValue = raw.Carts.Count == 0 ? 0 : Math.Round(discounted / raw.Carts.Count, 2),
            UserCount = raw.Users.Count,
            TodoDone = todoDone,
            TodoTotal = raw.Todos.Count,
            TodoDonePercent = raw.Todos.Count == 0 ? 0 : Math.Round(100.0 * todoDone / raw.Todos.Count, 1),

            InventoryByCategory = categories.Take(10).Select(c => new LabelValue(c.Category, Math.Round(c.InventoryValue / 1000, 1))).ToList(),
            RatingByCategory = categories.OrderByDescending(c => c.AvgRating).Take(10).Select(c => new LabelValue(c.Category, c.AvgRating)).ToList(),
            StockStatus = stockStatus,
            RevenueByCartBatch = revenueByBatch,
            OrderValueBuckets = orderBuckets,
            UsersByGender = raw.Users.GroupBy(u => u.Gender).OrderBy(g => g.Key).Select(g => new LabelValue(g.Key, g.Count())).ToList(),
            UsersByAge = ageBands.Select(a => new LabelValue(a.Name, raw.Users.Count(u => u.Age >= a.Min && u.Age <= a.Max))).ToList(),
            UsersByRole = raw.Users.GroupBy(u => u.Role).OrderByDescending(g => g.Count()).Select(g => new LabelValue(g.Key, g.Count())).ToList(),
            RecipesByCuisine = cuisines,
            SpendingFlow = spendingFlow,
            SpendingFlowTotal = Math.Round(spendingFlow.Sum(f => f.Value), 2),

            Categories = categories,
            LowStock = products.OrderBy(p => p.Stock).ThenBy(p => p.Title).Take(5).ToList(),
            TopRated = products.OrderByDescending(p => p.Rating).ThenBy(p => p.Title).Take(5).ToList(),
            TopCustomers = topCustomers,
            TopPosts = raw.Posts.OrderByDescending(p => p.Views).Take(5).ToList(),
        };
    }
}
