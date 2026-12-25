using BlazorUITestDesign.Models;

namespace BlazorUITestDesign.Api.Features.Inventory;

/// <summary>Inventory data access. Endpoints depend on this interface, not on Dapper or SQL Server.</summary>
public interface IInventoryRepository
{
    /// <summary>Runs Origin.USP_INVENTORY_DASHBOARD once and returns its result sets.</summary>
    Task<InventoryDashboard> GetDashboardAsync(InventoryDashboardQuery query, CancellationToken ct);
}
