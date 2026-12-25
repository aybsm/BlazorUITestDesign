using BlazorUITestDesign.Radzen;
using BlazorUITestDesign.Radzen.Services;
using BlazorUITestDesign.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using global::Radzen;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient());
builder.Services.AddScoped<DummyJsonClient>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ShippingFlowService>();
// Inventory pages read BlazorUITestDesign.Api (wwwroot/appsettings.json: InventoryApi:BaseUrl). The first call of
// a date runs the procedure (about 30 s), so the timeout is generous.
var inventoryApi = builder.Configuration["InventoryApi:BaseUrl"] ?? "http://localhost:5340/";
// The snapshot dates in the database, fixed in config: the pages open on LastDate. No LastDate = yesterday.
var inventoryFirstDate = DateTime.TryParse(builder.Configuration["InventoryApi:FirstDate"], out var firstDate) ? firstDate : new DateTime(2026, 12, 1);
DateTime? inventoryLastDate = DateTime.TryParse(builder.Configuration["InventoryApi:LastDate"], out var lastDate) ? lastDate : null;

// Sign-in: the API issues a JWT; JwtAuthStateProvider keeps it and tells [Authorize] pages who is signed in.
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<JwtAuthStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<JwtAuthStateProvider>());
builder.Services.AddScoped(sp => new ApiAuthClient(new HttpClient { BaseAddress = new Uri(inventoryApi) }));

// The inventory client's HttpClient runs through BearerTokenHandler, which adds the token to every request.
builder.Services.AddScoped(sp => new InventoryApiClient(
    new HttpClient(new BearerTokenHandler(sp.GetRequiredService<JwtAuthStateProvider>()))
    {
        BaseAddress = new Uri(inventoryApi),
        Timeout = TimeSpan.FromMinutes(3),
    },
    inventoryFirstDate,
    inventoryLastDate));
builder.Services.AddRadzenComponents();
// Keeps the picked theme across visits; index.html reads the same cookie name to preload the theme's CSS.
builder.Services.AddRadzenCookieThemeService(options =>
{
    options.Name = "rz-theme";
    options.Duration = TimeSpan.FromDays(365);
});

await builder.Build().RunAsync();
