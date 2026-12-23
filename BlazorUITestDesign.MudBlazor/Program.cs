using BlazorUITestDesign.MudBlazor;
using BlazorUITestDesign.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using global::MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient());
builder.Services.AddScoped<DummyJsonClient>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<ShippingFlowService>();
builder.Services.AddMudServices();

await builder.Build().RunAsync();
