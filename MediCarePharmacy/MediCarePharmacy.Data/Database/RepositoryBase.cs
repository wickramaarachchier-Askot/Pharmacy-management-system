using System.Data;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Database;

/// <summary>
/// Base class for ADO.NET repositories. Every command is parameterized
/// (protection against SQL injection) and connections are always disposed.
/// </summary>
public abstract class RepositoryBase
{
    protected readonly IDbConnectionFactory Factory;

    protected RepositoryBase(IDbConnectionFactory factory) => Factory = factory;

    protected Task<List<T>> QueryAsync<T>(string sql, Func<SqlDataReader, T> map, params (string Name, object? Value)[] parameters)
        => QueryCoreAsync(sql, map, CommandType.Text, parameters);

    protected Task<List<T>> QueryProcAsync<T>(string procedure, Func<SqlDataReader, T> map, params (string Name, object? Value)[] parameters)
        => QueryCoreAsync(procedure, map, CommandType.StoredProcedure, parameters);

    protected async Task<T?> QuerySingleAsync<T>(string sql, Func<SqlDataReader, T> map, params (string Name, object? Value)[] parameters) where T : class
        => (await QueryCoreAsync(sql, map, CommandType.Text, parameters)).FirstOrDefault();

    protected async Task<int> ExecuteAsync(string sql, params (string Name, object? Value)[] parameters)
    {
        try
        {
            await using var connection = Factory.CreateConnection();
            await connection.OpenAsync();
            await using var command = CreateCommand(connection, sql, CommandType.Text, parameters);
            return await command.ExecuteNonQueryAsync();
        }
        catch (SqlException ex) when (SqlErrorTranslator.IsConstraintViolation(ex))
        {
            throw SqlErrorTranslator.Translate(ex);
        }
    }

    protected async Task<T> ScalarAsync<T>(string sql, params (string Name, object? Value)[] parameters)
    {
        try
        {
            await using var connection = Factory.CreateConnection();
            await connection.OpenAsync();
            await using var command = CreateCommand(connection, sql, CommandType.Text, parameters);
            var value = await command.ExecuteScalarAsync();
            return ConvertScalar<T>(value);
        }
        catch (SqlException ex) when (SqlErrorTranslator.IsConstraintViolation(ex))
        {
            throw SqlErrorTranslator.Translate(ex);
        }
    }

    protected async Task<DataTable> QueryTableAsync(string sql, CommandType type, params (string Name, object? Value)[] parameters)
    {
        await using var connection = Factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = CreateCommand(connection, sql, type, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        var table = new DataTable();
        table.Load(reader);
        return table;
    }

    private async Task<List<T>> QueryCoreAsync<T>(string sql, Func<SqlDataReader, T> map, CommandType type, (string Name, object? Value)[] parameters)
    {
        await using var connection = Factory.CreateConnection();
        await connection.OpenAsync();
        await using var command = CreateCommand(connection, sql, type, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        var results = new List<T>();
        while (await reader.ReadAsync())
            results.Add(map(reader));
        return results;
    }

    protected static SqlCommand CreateCommand(SqlConnection connection, string sql, CommandType type,
        (string Name, object? Value)[] parameters, SqlTransaction? transaction = null)
    {
        var command = new SqlCommand(sql, connection, transaction) { CommandType = type, CommandTimeout = 60 };
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    protected static T ConvertScalar<T>(object? value)
    {
        if (value is null || value is DBNull) return default!;
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return (T)Convert.ChangeType(value, target);
    }

    /// <summary>Executes a command inside an existing transaction.</summary>
    protected static async Task<int> TxExecuteAsync(SqlConnection connection, SqlTransaction tx, string sql, params (string Name, object? Value)[] parameters)
    {
        await using var command = CreateCommand(connection, sql, CommandType.Text, parameters, tx);
        return await command.ExecuteNonQueryAsync();
    }

    protected static async Task<T> TxScalarAsync<T>(SqlConnection connection, SqlTransaction tx, string sql, params (string Name, object? Value)[] parameters)
    {
        await using var command = CreateCommand(connection, sql, CommandType.Text, parameters, tx);
        return ConvertScalar<T>(await command.ExecuteScalarAsync());
    }

    protected static async Task<List<T>> TxQueryAsync<T>(SqlConnection connection, SqlTransaction tx, string sql, Func<SqlDataReader, T> map, params (string Name, object? Value)[] parameters)
    {
        await using var command = CreateCommand(connection, sql, CommandType.Text, parameters, tx);
        await using var reader = await command.ExecuteReaderAsync();
        var results = new List<T>();
        while (await reader.ReadAsync())
            results.Add(map(reader));
        return results;
    }

    /// <summary>Rolls back without hiding the original exception if the transaction was already aborted by SQL Server.</summary>
    protected static async Task SafeRollbackAsync(SqlTransaction tx)
    {
        try
        {
            if (tx.Connection is not null)
                await tx.RollbackAsync();
        }
        catch (InvalidOperationException)
        {
            // Transaction already completed or rolled back by the server.
        }
        catch (SqlException)
        {
            // Connection broken; the server rolls back automatically.
        }
    }

    protected static Task InsertAuditAsync(SqlConnection connection, SqlTransaction tx, int? userId, string action, string entity, string? entityId, string? details)
        => TxExecuteAsync(connection, tx,
            "INSERT INTO dbo.AuditLogs (UserID, Action, EntityName, EntityID, Details) VALUES (@UserID, @Action, @Entity, @EntityID, @Details);",
            ("@UserID", userId), ("@Action", action), ("@Entity", entity), ("@EntityID", entityId), ("@Details", details));
}
