using Microsoft.Data.SqlClient;

namespace AdoNetDataService.Data;

/// <summary>
/// Creates SQL Server connections from the configured connection string.
/// Each repository method owns and disposes the connection it creates.
/// </summary>
public sealed class SqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' was not found.");
    }

    public SqlConnection CreateConnection() => new(_connectionString);
}
