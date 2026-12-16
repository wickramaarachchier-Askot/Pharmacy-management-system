using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Database;

/// <summary>Creates SQL Server connections from the connection string in appsettings.json.</summary>
public interface IDbConnectionFactory
{
    SqlConnection CreateConnection();
    Task<bool> CanConnectAsync();
}

public sealed class SqlConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("A database connection string is required. Check ConnectionStrings:MediCareDb in appsettings.json.", nameof(connectionString));
        _connectionString = connectionString;
    }

    public SqlConnection CreateConnection() => new(_connectionString);

    public async Task<bool> CanConnectAsync()
    {
        try
        {
            await using var connection = CreateConnection();
            await connection.OpenAsync();
            return true;
        }
        catch (SqlException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
