using BlazorUITestDesign.Radzen;
using BlazorUITestDesign.Services;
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
builder.Services.AddRadzenComponents();
// Keeps the picked theme across visits; index.html reads the same cookie name to preload the theme's CSS.
builder.Services.AddRadzenCookieThemeService(options =>
{
    options.Name = "rz-theme";
    options.Duration = TimeSpan.FromDays(365);
});

await builder.Build().RunAsync();
