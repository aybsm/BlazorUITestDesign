using System.Data;
using System.Diagnostics;
using BlazorUITestDesign.Api.Infrastructure;
using BlazorUITestDesign.Models;
using Dapper;
using Microsoft.Extensions.Options;

namespace BlazorUITestDesign.Api.Features.Inventory;

/// <summary>
/// Dapper implementation: one call to the dashboard procedure named in Inventory:Procedure
/// (Inv.USP_INVENTORY_DASHBOARD by default, or Origin.USP_INVENTORY_DASHBOARD), read-only, result sets read in order.
/// </summary>
public sealed class InventoryRepository(IDbConnectionFactory db, IOptions<InventoryOptions> options, ILogger<InventoryRepository> log)
    : IInventoryRepository
{
    public async Task<InventoryDashboard> GetDashboardAsync(InventoryDashboardQuery query, CancellationToken ct)
    {
        var procedure = options.Value.Procedure;
        var sw = Stopwatch.StartNew();
        await using var conn = await db.OpenAsync(ct);
        var cmd = new CommandDefinition(
            procedure,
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

        log.LogInformation("{Procedure} {Date:yyyy-MM-dd} chamber={Chamber} days={Days}: {Ms} ms",
            procedure, query.Date, query.Chamber ?? "-", query.Days, data.DbMilliseconds);
        return data;
    }

    // The inbound flow exists for the made-up data only (bookings and GR in schema Inb).
    private const string InboundFlowProcedure = "Inv.USP_INBOUND_FLOW";

    public async Task<InboundFlow> GetInboundFlowAsync(InboundFlowQuery query, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        await using var conn = await db.OpenAsync(ct);
        var cmd = new CommandDefinition(
            InboundFlowProcedure,
            new { query.Date, query.Days },
            commandType: CommandType.StoredProcedure,
            commandTimeout: 60,
            cancellationToken: ct);

        await using var grid = await conn.QueryMultipleAsync(cmd);
        var data = new InboundFlow
        {
            Summary = await grid.ReadSingleAsync<InboundFlowSummary>(),
            Links = (await grid.ReadAsync<InboundFlowLink>()).AsList(),
            ByClient = (await grid.ReadAsync<InboundFlowClient>()).AsList(),
        };
        data.DbMilliseconds = (int)sw.ElapsedMilliseconds;
        data.LoadedAtUtc = DateTime.UtcNow;

        log.LogInformation("{Procedure} {Date:yyyy-MM-dd} days={Days}: {Ms} ms",
            InboundFlowProcedure, query.Date, query.Days, data.DbMilliseconds);
        return data;
    }
}
