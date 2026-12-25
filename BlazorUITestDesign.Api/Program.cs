using Asp.Versioning;
using BlazorUITestDesign.Api.Features.Auth;
using BlazorUITestDesign.Api.Features.Health;
using BlazorUITestDesign.Api.Features.Inventory;
using BlazorUITestDesign.Api.Infrastructure;
using Serilog;

// Bootstrap logger: catches errors that happen before the host (and its configuration) is built.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Serilog replaces the default logger; sinks and levels come from the "Serilog" section of appsettings.
    builder.Services.AddSerilog((services, config) => config
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    // Cross-cutting services.
    builder.Services.AddProblemDetails();
    builder.Services.AddExceptionHandler<ApiExceptionHandler>();
    builder.Services.AddResponseCompression(o => o.EnableForHttps = true);
    builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();

    // API versioning: the version is part of the URL (/api/v1/...). Responses carry an api-supported-versions header.
    builder.Services.AddApiVersioning(o =>
        {
            o.DefaultApiVersion = new ApiVersion(1, 0);
            o.ReportApiVersions = true;
            o.ApiVersionReader = new UrlSegmentApiVersionReader();
        })
        .AddApiExplorer(o =>
        {
            o.GroupNameFormat = "'v'VVV";          // group name "v1": the OpenAPI document "v1" picks these endpoints
            o.SubstituteApiVersionInUrl = true;    // the document shows /api/v1/... instead of /api/v{version}/...
        });

    // One OpenAPI document per API version. Add AddOpenApi("v2") when a v2 appears.
    builder.Services.AddOpenApi("v1", o => o.AddBearerSecurity());

    // The Blazor apps run on other ports, so the browser needs CORS. Only the listed origins; GET, plus POST for login.
    // AllowAnyHeader covers the Authorization header the UI sends.
    var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
    builder.Services.AddCors(o => o.AddPolicy("ui", p => p.WithOrigins(origins).AllowAnyHeader().WithMethods("GET", "POST")));

    // Features: each one registers its own services and maps its own endpoints.
    builder.Services.AddAuthFeature(builder.Configuration);
    builder.Services.AddHealthFeature();
    builder.Services.AddInventoryFeature();

    var app = builder.Build();

    // One log line per request (method, path, status, milliseconds). Request bodies are never logged.
    // Outermost, so it logs the final status (e.g. 404 from the exception handler, not the raw exception as 500).
    app.UseSerilogRequestLogging();
    app.UseExceptionHandler();
    app.UseResponseCompression();
    app.UseCors("ui");
    // After CORS: a browser's preflight (OPTIONS, no token) must get its CORS answer, not a 401.
    app.UseAuthentication();
    app.UseAuthorization();

    if (app.Environment.IsDevelopment())
    {
        // OpenAPI document at /openapi/v1.json and Swagger UI at /swagger; never on a server.
        app.MapOpenApi();
        app.UseSwaggerUI(o =>
        {
            o.SwaggerEndpoint("/openapi/v1.json", "BlazorUITestDesign.Api v1");
            o.EnablePersistAuthorization(); // keep the pasted token across page reloads
        });
    }

    app.MapGet("/", () => Results.Text("BlazorUITestDesign.Api: GET /health, POST /api/v1/auth/login, GET /api/v1/inventory/dashboard (token) (Swagger UI at /swagger in Development)"))
       .ExcludeFromDescription();
    app.MapAuthEndpoints();
    app.MapHealthEndpoints();
    app.MapInventoryEndpoints();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    // HostAbortedException is thrown on purpose by design-time tools (e.g. OpenAPI generation); not an error.
    Log.Fatal(ex, "The API stopped because of an unhandled exception");
}
finally
{
    Log.CloseAndFlush();
}
