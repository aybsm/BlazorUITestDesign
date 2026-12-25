using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Api.Features.Inventory;

/// <summary>Inventory data access. Endpoints depend on this interface, not on Dapper or SQL Server.</summary>
public interface IInventoryRepository
{
    /// <summary>Runs the dashboard procedure (Inventory:Procedure) once and returns its result sets.</summary>
    Task<InventoryDashboard> GetDashboardAsync(InventoryDashboardQuery query, CancellationToken ct);

    /// <summary>Runs Inv.USP_INBOUND_FLOW once (made-up data only) and returns its result sets.</summary>
    Task<InboundFlow> GetInboundFlowAsync(InboundFlowQuery query, CancellationToken ct);
}
