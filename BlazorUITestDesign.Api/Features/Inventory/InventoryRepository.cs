using System.Data;
using System.Diagnostics;
using BlazorUITestDesign.Api.Infrastructure;
using BlazorUITestDesign.Models;
using Dapper;

namespace BlazorUITestDesign.Api.Features.Inventory;

/// <summary>Dapper implementation: one call to Origin.USP_INVENTORY_DASHBOARD (read-only), result sets read in order.</summary>
public sealed class InventoryRepository(IDbConnectionFactory db, ILogger<InventoryRepository> log) : IInventoryRepository
{
    public async Task<InventoryDashboard> GetDashboardAsync(InventoryDashboardQuery query, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        await using var conn = await db.OpenAsync(ct);
        var cmd = new CommandDefinition(
            "Origin.USP_INVENTORY_DASHBOARD",
            new { query.Date, query.Chamber, query.Days },
            commandType: CommandType.StoredProcedure,
            commandTimeout: 180,
            cancellationToken: ct);

        await using var grid = await conn.QueryMultipleAsync(cmd);
        var data = new InventoryDashboard
        {
            Summary = await grid.ReadSingleAsync<InventorySummary>(),
            ByChamber = (await grid.ReadAsync<ChamberOccupancy>()).AsList(),
            ByLevel = (await grid.ReadAsync<LevelOccupancy>()).AsList(),
            ExpiryByClient = (await grid.ReadAsync<ExpiryBucketRow>()).AsList(),
            Trend = (await grid.ReadAsync<InventoryTrendPoint>()).AsList(),
            LocationMap = (await grid.ReadAsync<LocationCell>()).AsList(),
            WeightByClient = (await grid.ReadAsync<WeightStatusRow>()).AsList(),
            // Result set 8 (weight issues per product) is left unread: the dashboard stays at pallet level.
        };
        data.DbMilliseconds = (int)sw.ElapsedMilliseconds;
        data.LoadedAtUtc = DateTime.UtcNow;

        log.LogInformation("USP_INVENTORY_DASHBOARD {Date:yyyy-MM-dd} chamber={Chamber} days={Days}: {Ms} ms",
            query.Date, query.Chamber ?? "-", query.Days, data.DbMilliseconds);
        return data;
    }
}
