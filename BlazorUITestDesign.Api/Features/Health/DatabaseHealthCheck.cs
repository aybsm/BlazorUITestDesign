using System.Diagnostics;
using BlazorUITestDesign.Api.Infrastructure;
using Dapper;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BlazorUITestDesign.Api.Features.Health;

/// <summary>Built-in health check: can we open a connection and run SELECT 1?</summary>
public sealed class DatabaseHealthCheck(IDbConnectionFactory db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await using var conn = await db.OpenAsync(ct);
            await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT 1", commandTimeout: 15, cancellationToken: ct));
            return HealthCheckResult.Healthy($"SELECT 1 in {sw.ElapsedMilliseconds} ms");
        }
        catch (DatabaseNotConfiguredException ex)
        {
            return HealthCheckResult.Unhealthy(ex.Message);
        }
        catch (Exception ex)
        {
            // The reason stays in the log; the answer only says the database is unreachable.
            return HealthCheckResult.Unhealthy("Cannot reach the database.", ex);
        }
    }
}
