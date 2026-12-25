using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace BlazorUITestDesign.Api.Infrastructure;

/// <summary>Creates connections for Dapper. Repositories ask for this instead of reading configuration themselves.</summary>
public interface IDbConnectionFactory
{
    /// <summary>Opens a new connection; the caller disposes it.</summary>
    Task<DbConnection> OpenAsync(CancellationToken ct);
}

/// <summary>Thrown when the connection string is missing; the exception handler turns it into 503.</summary>
public sealed class DatabaseNotConfiguredException(string name)
    : Exception($"Connection string '{name}' is not set (use dotnet user-secrets in Development, appsettings.Production.json or an environment variable on a server).");

public sealed class SqlConnectionFactory(IConfiguration config) : IDbConnectionFactory
{
    public const string ConnectionName = "Inventory";

    public async Task<DbConnection> OpenAsync(CancellationToken ct)
    {
        var cs = config.GetConnectionString(ConnectionName);
        if (string.IsNullOrWhiteSpace(cs)) throw new DatabaseNotConfiguredException(ConnectionName);

        var conn = new SqlConnection(cs);
        await conn.OpenAsync(ct);
        return conn;
    }
}
