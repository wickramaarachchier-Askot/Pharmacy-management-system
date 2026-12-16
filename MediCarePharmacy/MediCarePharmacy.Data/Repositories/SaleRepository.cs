using System.Data;
using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Exceptions;
using Microsoft.Data.SqlClient;

namespace MediCarePharmacy.Data.Repositories;

public class SaleRepository : RepositoryBase, ISaleRepository
{
    private const string HeaderSql = @"
SELECT s.SaleID, s.InvoiceNumber, s.SaleDate, s.CustomerID, c.CustomerName, c.Phone AS CustomerPhone, s.UserID,
       u.FullName AS CashierName, s.SubTotal, s.DiscountPercent, s.DiscountAmount, s.TotalAmount, s.Status,
       ISNULL((SELECT TOP 1 PaymentMethod FROM dbo.Payments p WHERE p.SaleID = s.SaleID), '') AS PaymentMethod,
       (SELECT ISNULL(SUM(Quantity), 0) FROM dbo.SaleDetails d WHERE d.SaleID = s.SaleID) AS ItemCount
FROM dbo.Sales s
JOIN dbo.Users u ON u.UserID = s.UserID
LEFT JOIN dbo.Customers c ON c.CustomerID = s.CustomerID";

    public SaleRepository(IDbConnectionFactory factory) : base(factory) { }

    private static Sale MapHeader(SqlDataReader r) => new()
    {
        SaleId = r.Int("SaleID"),
        InvoiceNumber = r.Str("InvoiceNumber"),
        SaleDate = r.Date("SaleDate"),
        CustomerId = r.IntN("CustomerID"),
        CustomerName = r.StrN("CustomerName") ?? "Walk-in Customer",
        CustomerPhone = r.StrN("CustomerPhone"),
        UserId = r.Int("UserID"),
        CashierName = r.Str("CashierName"),
        SubTotal = r.Dec("SubTotal"),
        DiscountPercent = r.Dec("DiscountPercent"),
        DiscountAmount = r.Dec("DiscountAmount"),
        TotalAmount = r.Dec("TotalAmount"),
        Status = r.Str("Status"),
        PaymentMethod = r.Str("PaymentMethod"),
        ItemCount = r.Int("ItemCount")
    };

    /// <summary>
    /// Records a sale in ONE database transaction:
    ///   1. locks every batch row and re-validates stock, expiry and price (defence against concurrent sales),
    ///   2. generates a unique invoice number,
    ///   3. inserts Sales, SaleDetails and Payments,
    ///   4. decrements stock with a guarded UPDATE (stock can never go negative),
    ///   5. writes an audit log entry.
    /// Any failure rolls everything back, so stock is updated only after a successful sale.
    /// </summary>
    public async Task<SaleCreateResult> CreateSaleAsync(SaleCreateModel model)
    {
        await using var connection = Factory.CreateConnection();
        await connection.OpenAsync();
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            var today = DateTime.Today;
            var costs = new Dictionary<int, decimal>();

            // 1. Lock and validate each batch (quantities aggregated per batch).
            foreach (var group in model.Lines.GroupBy(l => l.BatchId))
            {
                var requested = group.Sum(l => l.Quantity);
                var line = group.First();
                var rows = await TxQueryAsync(connection, tx, @"
SELECT b.BatchID, b.MedicineID, b.BatchNumber, b.AvailableQuantity, b.ExpiryDate, b.SellingPrice, b.PurchasePrice, m.MedicineName, m.Status
FROM dbo.MedicineBatches b WITH (UPDLOCK, ROWLOCK)
JOIN dbo.Medicines m ON m.MedicineID = b.MedicineID
WHERE b.BatchID = @BatchID;",
                    r => new
                    {
                        MedicineId = r.Int("MedicineID"),
                        BatchNumber = r.Str("BatchNumber"),
                        Available = r.Int("AvailableQuantity"),
                        Expiry = r.Date("ExpiryDate"),
                        Price = r.Dec("SellingPrice"),
                        Cost = r.Dec("PurchasePrice"),
                        Name = r.Str("MedicineName"),
                        Status = r.Str("Status")
                    }, ("@BatchID", group.Key));

                if (rows.Count == 0)
                    throw new BusinessRuleException($"The selected batch for {line.MedicineName} no longer exists.");

                var batch = rows[0];
                if (batch.MedicineId != line.MedicineId)
                    throw new BusinessRuleException($"Batch {batch.BatchNumber} does not belong to {line.MedicineName}.");
                if (batch.Status != "Active")
                    throw new BusinessRuleException($"{batch.Name} is inactive and cannot be sold.");
                if (batch.Expiry.Date <= today)
                    throw new BusinessRuleException($"Batch {batch.BatchNumber} of {batch.Name} expired on {batch.Expiry:yyyy-MM-dd} and cannot be sold.");
                if (batch.Available < requested)
                    throw new BusinessRuleException($"Insufficient stock for {batch.Name} (batch {batch.BatchNumber}). Available: {batch.Available}, requested: {requested}.");
                if (group.Any(l => l.UnitPrice != batch.Price))
                    throw new BusinessRuleException($"The price of {batch.Name} (batch {batch.BatchNumber}) has changed to {batch.Price:N2}. Please refresh the cart.");

                costs[group.Key] = batch.Cost;
            }

            // 2. Unique invoice number: INV-yyyyMMdd-0001 (range lock prevents duplicates; UNIQUE constraint is the final guard).
            var prefix = $"INV-{today:yyyyMMdd}-";
            var next = await TxScalarAsync<int>(connection, tx, @"
SELECT ISNULL(MAX(TRY_CAST(RIGHT(InvoiceNumber, 4) AS INT)), 0) + 1
FROM dbo.Sales WITH (UPDLOCK, HOLDLOCK)
WHERE InvoiceNumber LIKE @Prefix;", ("@Prefix", prefix + "%"));
            var invoiceNumber = $"{prefix}{next:0000}";

            // 3. Sale header.
            var header = await TxQueryAsync(connection, tx, @"
INSERT INTO dbo.Sales (InvoiceNumber, SaleDate, CustomerID, UserID, SubTotal, DiscountPercent, DiscountAmount, TotalAmount, Status)
OUTPUT INSERTED.SaleID, INSERTED.SaleDate
VALUES (@Invoice, SYSDATETIME(), @CustomerID, @UserID, @SubTotal, @DiscPct, @DiscAmt, @Total, 'Completed');",
                r => (Id: r.Int("SaleID"), Date: r.Date("SaleDate")),
                ("@Invoice", invoiceNumber), ("@CustomerID", model.CustomerId), ("@UserID", model.UserId), ("@SubTotal", model.SubTotal),
                ("@DiscPct", model.DiscountPercent), ("@DiscAmt", model.DiscountAmount), ("@Total", model.TotalAmount));
            var saleId = header[0].Id;

            // 4. Lines + guarded stock decrement.
            foreach (var line in model.Lines)
            {
                await TxExecuteAsync(connection, tx, @"
INSERT INTO dbo.SaleDetails (SaleID, MedicineID, BatchID, Quantity, UnitPrice, UnitCost, LineTotal)
VALUES (@SaleID, @MedicineID, @BatchID, @Qty, @Price, @Cost, @LineTotal);",
                    ("@SaleID", saleId), ("@MedicineID", line.MedicineId), ("@BatchID", line.BatchId), ("@Qty", line.Quantity),
                    ("@Price", line.UnitPrice), ("@Cost", costs[line.BatchId]),
                    ("@LineTotal", Math.Round(line.UnitPrice * line.Quantity, 2, MidpointRounding.AwayFromZero)));

                var affected = await TxExecuteAsync(connection, tx, @"
UPDATE dbo.MedicineBatches SET AvailableQuantity = AvailableQuantity - @Qty
WHERE BatchID = @BatchID AND AvailableQuantity >= @Qty AND ExpiryDate > @Today;",
                    ("@Qty", line.Quantity), ("@BatchID", line.BatchId), ("@Today", today));
                if (affected != 1)
                    throw new BusinessRuleException($"Stock for {line.MedicineName} changed during checkout. Please try again.");
            }

            // 5. Payment.
            await TxExecuteAsync(connection, tx, @"
INSERT INTO dbo.Payments (SaleID, PaymentMethod, AmountPaid, AmountTendered, ChangeGiven, ReferenceNumber)
VALUES (@SaleID, @Method, @Paid, @Tendered, @Change, @Reference);",
                ("@SaleID", saleId), ("@Method", model.PaymentMethod), ("@Paid", model.AmountPaid), ("@Tendered", model.AmountTendered),
                ("@Change", model.ChangeGiven), ("@Reference", SqlText.NullIfEmpty(model.ReferenceNumber)));

            await InsertAuditAsync(connection, tx, model.UserId, "Sale", "Sale", saleId.ToString(),
                $"{invoiceNumber}: {model.Lines.Sum(l => l.Quantity)} item(s), total {model.TotalAmount:N2}, {model.PaymentMethod}");

            await tx.CommitAsync();
            return new SaleCreateResult { SaleId = saleId, InvoiceNumber = invoiceNumber, SaleDate = header[0].Date };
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

    public async Task<Sale?> GetByIdAsync(int saleId)
    {
        var sale = await QuerySingleAsync(HeaderSql + " WHERE s.SaleID = @ID;", MapHeader, ("@ID", saleId));
        if (sale is null) return null;

        sale.Details = await QueryAsync(@"
SELECT d.SaleDetailID, d.SaleID, d.MedicineID, m.MedicineName, d.BatchID, b.BatchNumber, b.ExpiryDate,
       d.Quantity, d.UnitPrice, d.UnitCost, d.LineTotal
FROM dbo.SaleDetails d
JOIN dbo.Medicines m ON m.MedicineID = d.MedicineID
JOIN dbo.MedicineBatches b ON b.BatchID = d.BatchID
WHERE d.SaleID = @ID
ORDER BY d.SaleDetailID;",
            r => new SaleDetail
            {
                SaleDetailId = r.Int("SaleDetailID"),
                SaleId = r.Int("SaleID"),
                MedicineId = r.Int("MedicineID"),
                MedicineName = r.Str("MedicineName"),
                BatchId = r.Int("BatchID"),
                BatchNumber = r.Str("BatchNumber"),
                ExpiryDate = r.Date("ExpiryDate"),
                Quantity = r.Int("Quantity"),
                UnitPrice = r.Dec("UnitPrice"),
                UnitCost = r.Dec("UnitCost"),
                LineTotal = r.Dec("LineTotal")
            }, ("@ID", saleId));

        sale.Payment = (await QueryAsync(@"
SELECT TOP 1 PaymentID, SaleID, PaymentMethod, AmountPaid, AmountTendered, ChangeGiven, ReferenceNumber, PaymentDate
FROM dbo.Payments WHERE SaleID = @ID ORDER BY PaymentID;",
            r => new Payment
            {
                PaymentId = r.Int("PaymentID"),
                SaleId = r.Int("SaleID"),
                PaymentMethod = r.Str("PaymentMethod"),
                AmountPaid = r.Dec("AmountPaid"),
                AmountTendered = r.Dec("AmountTendered"),
                ChangeGiven = r.Dec("ChangeGiven"),
                ReferenceNumber = r.StrN("ReferenceNumber"),
                PaymentDate = r.Date("PaymentDate")
            }, ("@ID", saleId))).FirstOrDefault();

        return sale;
    }

    public Task<List<Sale>> GetRecentAsync(int count)
        => QueryAsync(HeaderSql.Replace("SELECT s.SaleID", "SELECT TOP (@Count) s.SaleID") + " ORDER BY s.SaleDate DESC, s.SaleID DESC;",
            MapHeader, ("@Count", count));
}
