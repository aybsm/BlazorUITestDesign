using BlazorUITestDesign.Models;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace BlazorUITestDesign.Api.Features.Inventory;

public static class InventoryEndpoints
{
    public static IServiceCollection AddInventoryFeature(this IServiceCollection services)
    {
        services.AddOptions<InventoryOptions>()
            .BindConfiguration(InventoryOptions.Section)
            .Validate(o => o.IsKnownProcedure(),
                $"Inventory:Procedure must be {InventoryOptions.FakeProcedure} or {InventoryOptions.OriginProcedure}.")
            .ValidateOnStart();
        services.AddMemoryCache();
        services.AddScoped<InventoryRepository>();
        services.AddScoped<IInventoryRepository, CachedInventoryRepository>();
        return services;
    }

    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder app)
    {
        // Versioned group: GET /api/v1/inventory/... A v2 would add .HasApiVersion(2.0) and its own handlers.
        var group = app.NewVersionedApi("Inventory")
            .MapGroup("/api/v{version:apiVersion}/inventory")
            .HasApiVersion(1.0)
            .RequireAuthorization() // every inventory endpoint needs a valid JWT (401 without one)
            .WithTags("Inventory");

        group.MapGet("/dashboard", GetDashboard)
            .WithName("GetInventoryDashboard")
            .WithSummary("Inventory dashboard for one SOH snapshot date")
            .WithDescription("Runs the dashboard procedure (Inventory:Procedure, default the made-up data) once. Past dates are cached for 6 hours; add refresh=true to skip the cache. " +
                             "chamber (e.g. 07 or M1) adds the location map of that chamber.")
            // Problems raised outside the handler (exception handler) are not visible to the generator: list them.
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        group.MapGet("/inbound-flow", GetInboundFlow)
            .WithName("GetInboundFlow")
            .WithSummary("Inbound flow in kg: client -> chamber type (accepted) or rejected / not received / pending -> chamber")
            .WithDescription("Runs Inv.USP_INBOUND_FLOW (made-up data only) for the booking dates date - days + 1 .. date (days default 7). " +
                             "Past dates are cached for 6 hours; add refresh=true to skip the cache.")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static async Task<Results<Ok<InboundFlow>, ProblemHttpResult>> GetInboundFlow(
        [AsParameters] InboundFlowRequest request, IInventoryRepository repository, CancellationToken ct)
    {
        if (!request.TryValidate(DateTime.Today, out var query, out var error))
            return TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);

        return TypedResults.Ok(await repository.GetInboundFlowAsync(query, ct));
    }

    // TypedResults + a Results<...> return type: the OpenAPI document lists every answer this endpoint can give.
    private static async Task<Results<Ok<InventoryDashboard>, ProblemHttpResult>> GetDashboard(
        [AsParameters] InventoryDashboardRequest request, IInventoryRepository repository, CancellationToken ct)
    {
        if (!request.TryValidate(DateTime.Today, out var query, out var error))
            return TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);

        return TypedResults.Ok(await repository.GetDashboardAsync(query, ct));
    }
}
