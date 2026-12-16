using System.Data;
using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Entities;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class SettingsRepository : RepositoryBase, ISettingsRepository
{
    public SettingsRepository(IDbConnectionFactory factory) : base(factory) { }

    public Task<List<SystemSetting>> GetAllAsync()
        => QueryAsync("SELECT SettingKey, SettingValue, Description, UpdatedAt FROM dbo.SystemSettings ORDER BY SettingKey;",
            r => new SystemSetting
            {
                SettingKey = r.Str("SettingKey"),
                SettingValue = r.Str("SettingValue"),
                Description = r.StrN("Description"),
                UpdatedAt = r.Date("UpdatedAt")
            });

    public async Task SaveAsync(IDictionary<string, string> values)
    {
        await using var connection = Factory.CreateConnection();
        await connection.OpenAsync();
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            foreach (var (key, value) in values)
            {
                await TxExecuteAsync(connection, tx, @"
MERGE dbo.SystemSettings AS target
USING (SELECT @Key AS SettingKey, @Value AS SettingValue) AS source
ON target.SettingKey = source.SettingKey
WHEN MATCHED THEN UPDATE SET SettingValue = source.SettingValue, UpdatedAt = SYSDATETIME()
WHEN NOT MATCHED THEN INSERT (SettingKey, SettingValue) VALUES (source.SettingKey, source.SettingValue);",
                    ("@Key", key), ("@Value", value ?? string.Empty));
            }
            await tx.CommitAsync();
        }
        catch
        {
            await SafeRollbackAsync(tx);
            throw;
        }
    }
}
