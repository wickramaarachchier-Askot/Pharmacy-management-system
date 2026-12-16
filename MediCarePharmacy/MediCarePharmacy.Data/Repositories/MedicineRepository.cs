using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class MedicineRepository : RepositoryBase, IMedicineRepository
{
    private const string SelectSql = @"
SELECT v.MedicineID, v.MedicineCode, v.MedicineName, v.GenericName, v.CategoryID, v.CategoryName, v.Manufacturer,
       m.Description, v.PurchasePrice, v.SellingPrice, v.ReorderLevel, v.Status,
       v.SellableStock, v.ExpiredStock, v.BatchCount, v.NextExpiry, m.CreatedAt
FROM dbo.vw_MedicineStock v
JOIN dbo.Medicines m ON m.MedicineID = v.MedicineID";

    public MedicineRepository(IDbConnectionFactory factory) : base(factory) { }

    private static Medicine Map(SqlDataReader r) => new()
    {
        MedicineId = r.Int("MedicineID"),
        MedicineCode = r.Str("MedicineCode"),
        MedicineName = r.Str("MedicineName"),
        GenericName = r.Str("GenericName"),
        CategoryId = r.Int("CategoryID"),
        CategoryName = r.Str("CategoryName"),
        Manufacturer = r.Str("Manufacturer"),
        Description = r.StrN("Description"),
        PurchasePrice = r.Dec("PurchasePrice"),
        SellingPrice = r.Dec("SellingPrice"),
        ReorderLevel = r.Int("ReorderLevel"),
        Status = r.Str("Status"),
        SellableStock = r.Int("SellableStock"),
        ExpiredStock = r.Int("ExpiredStock"),
        BatchCount = r.Int("BatchCount"),
        NextExpiry = r.DateN("NextExpiry"),
        CreatedAt = r.Date("CreatedAt")
    };

    public Task<List<Medicine>> GetAllAsync(MedicineFilter filter)
        => QueryAsync(SelectSql + @"
WHERE (@Search IS NULL OR v.MedicineName LIKE @Search OR v.GenericName LIKE @Search OR v.MedicineCode LIKE @Search)
  AND (@CategoryID IS NULL OR v.CategoryID = @CategoryID)
  AND (@Manufacturer IS NULL OR v.Manufacturer = @Manufacturer)
  AND (@Status IS NULL OR v.Status = @Status)
ORDER BY v.MedicineName;", Map,
            ("@Search", SqlText.Like(filter.Search)), ("@CategoryID", filter.CategoryId),
            ("@Manufacturer", SqlText.NullIfEmpty(filter.Manufacturer)), ("@Status", SqlText.NullIfEmpty(filter.Status)));

    public Task<Medicine?> GetByIdAsync(int medicineId)
        => QuerySingleAsync(SelectSql + " WHERE v.MedicineID = @ID;", Map, ("@ID", medicineId));

    public Task<List<Medicine>> GetByCategoryAsync(int categoryId)
        => QueryAsync(SelectSql + " WHERE v.CategoryID = @ID ORDER BY v.MedicineName;", Map, ("@ID", categoryId));

    public Task<List<string>> GetManufacturersAsync()
        => QueryAsync("SELECT DISTINCT Manufacturer FROM dbo.Medicines ORDER BY Manufacturer;", r => r.Str("Manufacturer"));

    public async Task<string> GetNextCodeAsync()
    {
        var next = await ScalarAsync<int>(
            "SELECT ISNULL(MAX(TRY_CAST(SUBSTRING(MedicineCode, 5, 16) AS INT)), 0) + 1 FROM dbo.Medicines WHERE MedicineCode LIKE 'MED-%';");
        return $"MED-{next:0000}";
    }

    public async Task<bool> CodeExistsAsync(string code, int? excludeId)
        => await ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Medicines WHERE MedicineCode = @Code AND (@ExcludeID IS NULL OR MedicineID <> @ExcludeID);",
            ("@Code", code.Trim()), ("@ExcludeID", excludeId)) > 0;

    public Task<int> AddAsync(Medicine m)
        => ScalarAsync<int>(@"
INSERT INTO dbo.Medicines (MedicineCode, MedicineName, GenericName, CategoryID, Manufacturer, Description, PurchasePrice, SellingPrice, ReorderLevel, Status)
OUTPUT INSERTED.MedicineID
VALUES (@Code, @Name, @Generic, @CategoryID, @Manufacturer, @Description, @PurchasePrice, @SellingPrice, @ReorderLevel, @Status);",
            ("@Code", m.MedicineCode.Trim().ToUpperInvariant()), ("@Name", m.MedicineName.Trim()), ("@Generic", m.GenericName.Trim()),
            ("@CategoryID", m.CategoryId), ("@Manufacturer", m.Manufacturer.Trim()), ("@Description", SqlText.NullIfEmpty(m.Description)),
            ("@PurchasePrice", m.PurchasePrice), ("@SellingPrice", m.SellingPrice), ("@ReorderLevel", m.ReorderLevel), ("@Status", m.Status));

    public Task UpdateAsync(Medicine m)
        => ExecuteAsync(@"
UPDATE dbo.Medicines
SET MedicineCode = @Code, MedicineName = @Name, GenericName = @Generic, CategoryID = @CategoryID, Manufacturer = @Manufacturer,
    Description = @Description, PurchasePrice = @PurchasePrice, SellingPrice = @SellingPrice, ReorderLevel = @ReorderLevel,
    Status = @Status, UpdatedAt = SYSDATETIME()
WHERE MedicineID = @ID;",
            ("@Code", m.MedicineCode.Trim().ToUpperInvariant()), ("@Name", m.MedicineName.Trim()), ("@Generic", m.GenericName.Trim()),
            ("@CategoryID", m.CategoryId), ("@Manufacturer", m.Manufacturer.Trim()), ("@Description", SqlText.NullIfEmpty(m.Description)),
            ("@PurchasePrice", m.PurchasePrice), ("@SellingPrice", m.SellingPrice), ("@ReorderLevel", m.ReorderLevel),
            ("@Status", m.Status), ("@ID", m.MedicineId));

    public async Task<bool> HasTransactionsAsync(int medicineId)
        => await ScalarAsync<int>(@"
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.MedicineBatches WHERE MedicineID = @ID)
              OR EXISTS (SELECT 1 FROM dbo.SaleDetails WHERE MedicineID = @ID)
              OR EXISTS (SELECT 1 FROM dbo.PurchaseDetails WHERE MedicineID = @ID)
            THEN 1 ELSE 0 END;", ("@ID", medicineId)) == 1;

    public Task DeleteAsync(int medicineId)
        => ExecuteAsync("DELETE FROM dbo.Medicines WHERE MedicineID = @ID;", ("@ID", medicineId));

    public Task<List<Medicine>> SearchSellableAsync(string? search)
        => QueryAsync(SelectSql.Replace("SELECT v.MedicineID", "SELECT TOP 50 v.MedicineID") + @"
WHERE v.Status = 'Active' AND v.SellableStock > 0
  AND (@Search IS NULL OR v.MedicineName LIKE @Search OR v.GenericName LIKE @Search OR v.MedicineCode LIKE @Search)
ORDER BY v.MedicineName;", Map, ("@Search", SqlText.Like(search)));
}
