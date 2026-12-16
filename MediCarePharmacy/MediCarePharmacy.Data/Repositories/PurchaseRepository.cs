using System.Data;
using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Exceptions;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class PurchaseRepository : RepositoryBase, IPurchaseRepository
{
    private const string HeaderSql = @"
SELECT p.PurchaseID, p.PurchaseNumber, p.SupplierID, s.CompanyName AS SupplierName, p.InvoiceNumber, p.PurchaseDate,
       p.TotalAmount, p.Status, p.Notes, p.CreatedBy, cu.FullName AS CreatedByName, ru.FullName AS ReceivedByName, p.ReceivedAt,
       (SELECT COUNT(*) FROM dbo.PurchaseDetails d WHERE d.PurchaseID = p.PurchaseID) AS ItemCount
FROM dbo.Purchases p
JOIN dbo.Suppliers s ON s.SupplierID = p.SupplierID
JOIN dbo.Users cu ON cu.UserID = p.CreatedBy
LEFT JOIN dbo.Users ru ON ru.UserID = p.ReceivedBy";

    private const string DetailSql = @"
SELECT d.PurchaseDetailID, d.PurchaseID, d.MedicineID, m.MedicineCode, m.MedicineName, d.BatchNumber, d.ManufacturingDate,
       d.ExpiryDate, d.Quantity, d.UnitCost, d.SellingPrice, d.BatchID
FROM dbo.PurchaseDetails d
JOIN dbo.Medicines m ON m.MedicineID = d.MedicineID
WHERE d.PurchaseID = @ID
ORDER BY d.PurchaseDetailID;";

    public PurchaseRepository(IDbConnectionFactory factory) : base(factory) { }

    private static Purchase MapHeader(SqlDataReader r) => new()
    {
        PurchaseId = r.Int("PurchaseID"),
        PurchaseNumber = r.Str("PurchaseNumber"),
        SupplierId = r.Int("SupplierID"),
        SupplierName = r.Str("SupplierName"),
        InvoiceNumber = r.Str("InvoiceNumber"),
        PurchaseDate = r.Date("PurchaseDate"),
        TotalAmount = r.Dec("TotalAmount"),
        Status = r.Str("Status"),
        Notes = r.StrN("Notes"),
        CreatedBy = r.Int("CreatedBy"),
        CreatedByName = r.Str("CreatedByName"),
        ReceivedByName = r.StrN("ReceivedByName"),
        ReceivedAt = r.DateN("ReceivedAt"),
        ItemCount = r.Int("ItemCount")
    };

    private static PurchaseDetail MapDetail(SqlDataReader r) => new()
    {
        PurchaseDetailId = r.Int("PurchaseDetailID"),
        PurchaseId = r.Int("PurchaseID"),
        MedicineId = r.Int("MedicineID"),
        MedicineCode = r.Str("MedicineCode"),
        MedicineName = r.Str("MedicineName"),
        BatchNumber = r.Str("BatchNumber"),
        ManufacturingDate = r.Date("ManufacturingDate"),
        ExpiryDate = r.Date("ExpiryDate"),
        Quantity = r.Int("Quantity"),
        UnitCost = r.Dec("UnitCost"),
        SellingPrice = r.Dec("SellingPrice"),
        BatchId = r.IntN("BatchID")
    };

    public Task<List<Purchase>> GetAllAsync(PurchaseFilter f)
        => QueryAsync(HeaderSql + @"
WHERE p.PurchaseDate >= @From AND p.PurchaseDate <= @To
  AND (@SupplierID IS NULL OR p.SupplierID = @SupplierID)
  AND (@Status IS NULL OR p.Status = @Status)
  AND (@Search IS NULL OR p.PurchaseNumber LIKE @Search OR p.InvoiceNumber LIKE @Search OR s.CompanyName LIKE @Search)
ORDER BY p.PurchaseDate DESC, p.PurchaseID DESC;", MapHeader,
            ("@From", f.From.Date), ("@To", f.To.Date), ("@SupplierID", f.SupplierId),
            ("@Status", SqlText.NullIfEmpty(f.Status)), ("@Search", SqlText.Like(f.Search)));

    public async Task<Purchase?> GetByIdAsync(int purchaseId)
    {
        var purchase = await QuerySingleAsync(HeaderSql + " WHERE p.PurchaseID = @ID;", MapHeader, ("@ID", purchaseId));
        if (purchase is null) return null;
        purchase.Details = await QueryAsync(DetailSql, MapDetail, ("@ID", purchaseId));
        return purchase;
    }

    public async Task<bool> InvoiceExistsAsync(int supplierId, string invoiceNumber)
        => await ScalarAsync<int>("SELECT COUNT(1) FROM dbo.Purchases WHERE SupplierID = @SupplierID AND InvoiceNumber = @Invoice;",
            ("@SupplierID", supplierId), ("@Invoice", invoiceNumber.Trim())) > 0;

    /// <summary>Saves a purchase order (header + details) in one transaction. Stock is NOT changed until the order is received.</summary>
    public async Task<Purchase> CreateAsync(Purchase purchase, int userId)
    {
        await using var connection = Factory.CreateConnection();
        await connection.OpenAsync();
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var prefix = $"PO-{purchase.PurchaseDate:yyyyMMdd}-";
            var next = await TxScalarAsync<int>(connection, tx, @"
SELECT ISNULL(MAX(TRY_CAST(RIGHT(PurchaseNumber, 3) AS INT)), 0) + 1
FROM dbo.Purchases WITH (UPDLOCK, HOLDLOCK)
WHERE PurchaseNumber LIKE @Prefix;", ("@Prefix", prefix + "%"));
            purchase.PurchaseNumber = $"{prefix}{next:000}";
            purchase.TotalAmount = purchase.Details.Sum(d => d.LineTotal);

            purchase.PurchaseId = await TxScalarAsync<int>(connection, tx, @"
INSERT INTO dbo.Purchases (PurchaseNumber, SupplierID, InvoiceNumber, PurchaseDate, TotalAmount, Status, Notes, CreatedBy)
OUTPUT INSERTED.PurchaseID
VALUES (@Number, @SupplierID, @Invoice, @Date, @Total, 'Pending', @Notes, @UserID);",
                ("@Number", purchase.PurchaseNumber), ("@SupplierID", purchase.SupplierId), ("@Invoice", purchase.InvoiceNumber.Trim()),
                ("@Date", purchase.PurchaseDate.Date), ("@Total", purchase.TotalAmount), ("@Notes", SqlText.NullIfEmpty(purchase.Notes)),
                ("@UserID", userId));

            foreach (var d in purchase.Details)
            {
                await TxExecuteAsync(connection, tx, @"
INSERT INTO dbo.PurchaseDetails (PurchaseID, MedicineID, BatchNumber, ManufacturingDate, ExpiryDate, Quantity, UnitCost, SellingPrice)
VALUES (@PurchaseID, @MedicineID, @BatchNumber, @Mfg, @Expiry, @Qty, @Cost, @Sell);",
                    ("@PurchaseID", purchase.PurchaseId), ("@MedicineID", d.MedicineId), ("@BatchNumber", d.BatchNumber.Trim().ToUpperInvariant()),
                    ("@Mfg", d.ManufacturingDate.Date), ("@Expiry", d.ExpiryDate.Date), ("@Qty", d.Quantity), ("@Cost", d.UnitCost),
                    ("@Sell", d.SellingPrice));
            }

            await InsertAuditAsync(connection, tx, userId, "Create", "Purchase", purchase.PurchaseId.ToString(),
                $"{purchase.PurchaseNumber} created ({purchase.Details.Count} items, total {purchase.TotalAmount:N2})");

            await tx.CommitAsync();
            purchase.Status = "Pending";
            return purchase;
        }
        catch (SqlException ex) when (SqlErrorTranslator.IsConstraintViolation(ex))
        {
            await SafeRollbackAsync(tx);
            throw SqlErrorTranslator.Translate(ex);
        }
        catch
        {
            await SafeRollbackAsync(tx);
            throw;
        }
    }

    /// <summary>
    /// Confirms delivery of a pending purchase and updates inventory in a single transaction.
    /// The conditional status update guarantees stock is added only once, even if two users click "Receive" together.
    /// </summary>
    public async Task ReceiveAsync(int purchaseId, int userId)
    {
        await using var connection = Factory.CreateConnection();
        await connection.OpenAsync();
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var updated = await TxExecuteAsync(connection, tx, @"
UPDATE dbo.Purchases SET Status = 'Received', ReceivedBy = @UserID, ReceivedAt = SYSDATETIME()
WHERE PurchaseID = @ID AND Status = 'Pending';", ("@UserID", userId), ("@ID", purchaseId));
            if (updated != 1)
                throw new BusinessRuleException("This purchase order has already been received or cancelled. Stock was not changed.");

            var supplierId = await TxScalarAsync<int>(connection, tx, "SELECT SupplierID FROM dbo.Purchases WHERE PurchaseID = @ID;", ("@ID", purchaseId));
            var details = await TxQueryAsync(connection, tx, DetailSql, MapDetail, ("@ID", purchaseId));
            if (details.Count == 0)
                throw new BusinessRuleException("The purchase order has no items to receive.");

            foreach (var d in details)
            {
                var existing = await TxQueryAsync(connection, tx, @"
SELECT BatchID, ExpiryDate FROM dbo.MedicineBatches WITH (UPDLOCK, HOLDLOCK)
WHERE MedicineID = @MedicineID AND BatchNumber = @BatchNumber;",
                    r => (BatchId: r.Int("BatchID"), Expiry: r.Date("ExpiryDate")),
                    ("@MedicineID", d.MedicineId), ("@BatchNumber", d.BatchNumber));

                int batchId;
                if (existing.Count > 0)
                {
                    if (existing[0].Expiry.Date != d.ExpiryDate.Date)
                        throw new BusinessRuleException($"Batch {d.BatchNumber} of {d.MedicineName} already exists with a different expiry date ({existing[0].Expiry:yyyy-MM-dd}).");

                    batchId = existing[0].BatchId;
                    await TxExecuteAsync(connection, tx, @"
UPDATE dbo.MedicineBatches
SET AvailableQuantity = AvailableQuantity + @Qty, PurchasePrice = @Cost, SellingPrice = @Sell, SupplierID = @SupplierID
WHERE BatchID = @BatchID;",
                        ("@Qty", d.Quantity), ("@Cost", d.UnitCost), ("@Sell", d.SellingPrice), ("@SupplierID", supplierId), ("@BatchID", batchId));
                }
                else
                {
                    batchId = await TxScalarAsync<int>(connection, tx, @"
INSERT INTO dbo.MedicineBatches (MedicineID, BatchNumber, SupplierID, PurchasePrice, SellingPrice, AvailableQuantity, ManufacturingDate, ExpiryDate)
OUTPUT INSERTED.BatchID
VALUES (@MedicineID, @BatchNumber, @SupplierID, @Cost, @Sell, @Qty, @Mfg, @Expiry);",
                        ("@MedicineID", d.MedicineId), ("@BatchNumber", d.BatchNumber), ("@SupplierID", supplierId), ("@Cost", d.UnitCost),
                        ("@Sell", d.SellingPrice), ("@Qty", d.Quantity), ("@Mfg", d.ManufacturingDate.Date), ("@Expiry", d.ExpiryDate.Date));
                }

                await TxExecuteAsync(connection, tx, "UPDATE dbo.PurchaseDetails SET BatchID = @BatchID WHERE PurchaseDetailID = @DetailID;",
                    ("@BatchID", batchId), ("@DetailID", d.PurchaseDetailId));
            }

            await InsertAuditAsync(connection, tx, userId, "Receive", "Purchase", purchaseId.ToString(),
                $"Purchase received; {details.Count} batch line(s), {details.Sum(x => x.Quantity)} units added to stock");

            await tx.CommitAsync();
        }
        catch (SqlException ex) when (SqlErrorTranslator.IsConstraintViolation(ex))
        {
            await SafeRollbackAsync(tx);
            throw SqlErrorTranslator.Translate(ex);
        }
        catch
        {
            await SafeRollbackAsync(tx);
            throw;
        }
    }

    public async Task CancelAsync(int purchaseId, int userId)
    {
        await using var connection = Factory.CreateConnection();
        await connection.OpenAsync();
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var updated = await TxExecuteAsync(connection, tx,
                "UPDATE dbo.Purchases SET Status = 'Cancelled' WHERE PurchaseID = @ID AND Status = 'Pending';", ("@ID", purchaseId));
            if (updated != 1)
                throw new BusinessRuleException("Only pending purchase orders can be cancelled.");

            await InsertAuditAsync(connection, tx, userId, "Cancel", "Purchase", purchaseId.ToString(), "Purchase order cancelled");
            await tx.CommitAsync();
        }
        catch
        {
            await SafeRollbackAsync(tx);
            throw;
        }
    }
}
