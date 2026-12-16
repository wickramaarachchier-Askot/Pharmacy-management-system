using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class BatchRepository : RepositoryBase, IBatchRepository
{
    private const string SelectSql = @"
SELECT b.BatchID, b.MedicineID, m.MedicineCode, m.MedicineName, b.BatchNumber, b.SupplierID, s.CompanyName AS SupplierName,
       b.PurchasePrice, b.SellingPrice, b.AvailableQuantity, b.ManufacturingDate, b.ExpiryDate, b.ReceivedDate
FROM dbo.MedicineBatches b
JOIN dbo.Medicines m ON m.MedicineID = b.MedicineID
LEFT JOIN dbo.Suppliers s ON s.SupplierID = b.SupplierID";

    public BatchRepository(IDbConnectionFactory factory) : base(factory) { }

    internal static MedicineBatch Map(SqlDataReader r) => new()
    {
        BatchId = r.Int("BatchID"),
        MedicineId = r.Int("MedicineID"),
        MedicineCode = r.Str("MedicineCode"),
        MedicineName = r.Str("MedicineName"),
        BatchNumber = r.Str("BatchNumber"),
        SupplierId = r.IntN("SupplierID"),
        SupplierName = r.StrN("SupplierName"),
        PurchasePrice = r.Dec("PurchasePrice"),
        SellingPrice = r.Dec("SellingPrice"),
        AvailableQuantity = r.Int("AvailableQuantity"),
        ManufacturingDate = r.Date("ManufacturingDate"),
        ExpiryDate = r.Date("ExpiryDate"),
        ReceivedDate = r.Date("ReceivedDate")
    };

    /// <summary>
    /// Status filter values follow the BatchStatusFilter enum:
    /// 0 All, 1 In stock, 2 Low stock medicines, 3 Expiring soon, 4 Expired (with stock), 5 Out of stock.
    /// </summary>
    public Task<List<MedicineBatch>> GetAllAsync(BatchFilter filter)
        => QueryAsync(SelectSql + @"
WHERE (@Search IS NULL OR m.MedicineName LIKE @Search OR m.MedicineCode LIKE @Search OR b.BatchNumber LIKE @Search OR s.CompanyName LIKE @Search)
  AND (@MedicineID IS NULL OR b.MedicineID = @MedicineID)
  AND (   @Status = 0
       OR (@Status = 1 AND b.AvailableQuantity > 0 AND b.ExpiryDate > @Today)
       OR (@Status = 2 AND b.MedicineID IN (SELECT MedicineID FROM dbo.vw_MedicineStock WHERE Status = 'Active' AND SellableStock <= ReorderLevel))
       OR (@Status = 3 AND b.AvailableQuantity > 0 AND b.ExpiryDate > @Today AND b.ExpiryDate <= DATEADD(DAY, @Days, @Today))
       OR (@Status = 4 AND b.AvailableQuantity > 0 AND b.ExpiryDate <= @Today)
       OR (@Status = 5 AND b.AvailableQuantity = 0))
ORDER BY b.ExpiryDate, m.MedicineName;", Map,
            ("@Search", SqlText.Like(filter.Search)), ("@MedicineID", filter.MedicineId), ("@Status", (int)filter.Status),
            ("@Today", DateTime.Today), ("@Days", filter.ExpiryAlertDays));

    public Task<MedicineBatch?> GetByIdAsync(int batchId)
        => QuerySingleAsync(SelectSql + " WHERE b.BatchID = @ID;", Map, ("@ID", batchId));

    /// <summary>Non-expired batches with stock, ordered First-Expired-First-Out.</summary>
    public Task<List<MedicineBatch>> GetSellableBatchesAsync(int medicineId)
        => QueryAsync(SelectSql + @"
WHERE b.MedicineID = @ID AND b.AvailableQuantity > 0 AND b.ExpiryDate > @Today
ORDER BY b.ExpiryDate, b.BatchID;", Map, ("@ID", medicineId), ("@Today", DateTime.Today));

    public async Task<bool> BatchNumberExistsAsync(int medicineId, string batchNumber, int? excludeId)
        => await ScalarAsync<int>(@"
SELECT COUNT(1) FROM dbo.MedicineBatches
WHERE MedicineID = @MedicineID AND BatchNumber = @BatchNumber AND (@ExcludeID IS NULL OR BatchID <> @ExcludeID);",
            ("@MedicineID", medicineId), ("@BatchNumber", batchNumber.Trim()), ("@ExcludeID", excludeId)) > 0;

    public Task<int> AddAsync(MedicineBatch b)
        => ScalarAsync<int>(@"
INSERT INTO dbo.MedicineBatches (MedicineID, BatchNumber, SupplierID, PurchasePrice, SellingPrice, AvailableQuantity, ManufacturingDate, ExpiryDate)
OUTPUT INSERTED.BatchID
VALUES (@MedicineID, @BatchNumber, @SupplierID, @PurchasePrice, @SellingPrice, @Quantity, @Mfg, @Expiry);",
            ("@MedicineID", b.MedicineId), ("@BatchNumber", b.BatchNumber.Trim().ToUpperInvariant()), ("@SupplierID", b.SupplierId),
            ("@PurchasePrice", b.PurchasePrice), ("@SellingPrice", b.SellingPrice), ("@Quantity", b.AvailableQuantity),
            ("@Mfg", b.ManufacturingDate.Date), ("@Expiry", b.ExpiryDate.Date));

    public Task UpdateAsync(MedicineBatch b)
        => ExecuteAsync(@"
UPDATE dbo.MedicineBatches
SET BatchNumber = @BatchNumber, SupplierID = @SupplierID, PurchasePrice = @PurchasePrice, SellingPrice = @SellingPrice,
    AvailableQuantity = @Quantity, ManufacturingDate = @Mfg, ExpiryDate = @Expiry
WHERE BatchID = @ID;",
            ("@BatchNumber", b.BatchNumber.Trim().ToUpperInvariant()), ("@SupplierID", b.SupplierId), ("@PurchasePrice", b.PurchasePrice),
            ("@SellingPrice", b.SellingPrice), ("@Quantity", b.AvailableQuantity), ("@Mfg", b.ManufacturingDate.Date),
            ("@Expiry", b.ExpiryDate.Date), ("@ID", b.BatchId));

    public Task<List<StockAlert>> GetLowStockAsync()
        => QueryProcAsync("dbo.sp_GetLowStockMedicines", r => new StockAlert
        {
            MedicineId = r.Int("MedicineID"),
            MedicineCode = r.Str("MedicineCode"),
            MedicineName = r.Str("MedicineName"),
            CategoryName = r.Str("CategoryName"),
            Manufacturer = r.Str("Manufacturer"),
            SellableStock = r.Int("SellableStock"),
            ReorderLevel = r.Int("ReorderLevel"),
            ExpiredStock = r.Int("ExpiredStock")
        });

    public Task<List<MedicineBatch>> GetExpiryAlertsAsync(int days, string mode)
        => QueryProcAsync("dbo.sp_GetExpiryAlerts", Map, ("@Days", days), ("@Mode", mode));

    public async Task<StockSummary> GetStockSummaryAsync()
    {
        var list = await QueryAsync(@"
SELECT COUNT(*) AS ActiveMedicines,
       ISNULL(SUM(CASE WHEN SellableStock > ReorderLevel THEN 1 ELSE 0 END), 0) AS InStock,
       ISNULL(SUM(CASE WHEN SellableStock > 0 AND SellableStock <= ReorderLevel THEN 1 ELSE 0 END), 0) AS LowStock,
       ISNULL(SUM(CASE WHEN SellableStock = 0 THEN 1 ELSE 0 END), 0) AS OutOfStock,
       ISNULL(SUM(SellableStock), 0) AS TotalUnits,
       (SELECT ISNULL(SUM(AvailableQuantity * PurchasePrice), 0) FROM dbo.MedicineBatches WHERE ExpiryDate > @Today) AS CostValue,
       (SELECT ISNULL(SUM(AvailableQuantity * SellingPrice), 0) FROM dbo.MedicineBatches WHERE ExpiryDate > @Today) AS RetailValue
FROM dbo.vw_MedicineStock
WHERE Status = 'Active';",
            r => new StockSummary
            {
                ActiveMedicines = r.Int("ActiveMedicines"),
                InStock = r.Int("InStock"),
                LowStock = r.Int("LowStock"),
                OutOfStock = r.Int("OutOfStock"),
                TotalUnits = r.Int("TotalUnits"),
                StockCostValue = r.Dec("CostValue"),
                StockRetailValue = r.Dec("RetailValue")
            }, ("@Today", DateTime.Today));
        return list.FirstOrDefault() ?? new StockSummary();
    }
}
