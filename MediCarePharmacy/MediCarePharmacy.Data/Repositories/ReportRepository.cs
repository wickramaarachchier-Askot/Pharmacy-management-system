using System.Data;
using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.Enums;

namespace MediCarePharmacy.Data.Repositories;

/// <summary>
/// Report queries. Column aliases become the report column headers, so every report is
/// produced directly from live database records.
/// </summary>
public class ReportRepository : RepositoryBase, IReportRepository
{
    private const string SalesSql = @"
SELECT s.InvoiceNumber AS [Invoice No], s.SaleDate AS [Date & Time], ISNULL(c.CustomerName, 'Walk-in') AS [Customer],
       u.FullName AS [Cashier], (SELECT ISNULL(SUM(Quantity), 0) FROM dbo.SaleDetails d WHERE d.SaleID = s.SaleID) AS [Items],
       ISNULL(p.PaymentMethod, '') AS [Payment], s.SubTotal AS [Sub Total], s.DiscountAmount AS [Discount], s.TotalAmount AS [Total]
FROM dbo.Sales s
JOIN dbo.Users u ON u.UserID = s.UserID
LEFT JOIN dbo.Customers c ON c.CustomerID = s.CustomerID
OUTER APPLY (SELECT TOP 1 PaymentMethod FROM dbo.Payments WHERE SaleID = s.SaleID ORDER BY PaymentID) p
WHERE s.Status = 'Completed' AND s.SaleDate >= @From AND s.SaleDate < @ToExclusive
ORDER BY s.SaleDate;";

    private const string InventorySql = @"
SELECT MedicineCode AS [Code], MedicineName AS [Medicine], GenericName AS [Generic Name], CategoryName AS [Category],
       Manufacturer AS [Manufacturer], SellingPrice AS [Selling Price], SellableStock AS [Stock], ReorderLevel AS [Reorder Level],
       ExpiredStock AS [Expired Qty], NextExpiry AS [Next Expiry],
       CASE WHEN SellableStock = 0 THEN 'Out of stock' WHEN SellableStock <= ReorderLevel THEN 'Low stock' ELSE 'OK' END AS [Stock Status]
FROM dbo.vw_MedicineStock
WHERE Status = 'Active' {0}
ORDER BY {1};";

    private const string ExpiredSql = @"
SELECT m.MedicineCode AS [Code], m.MedicineName AS [Medicine], b.BatchNumber AS [Batch No], ISNULL(s.CompanyName, '-') AS [Supplier],
       b.AvailableQuantity AS [Qty], b.ExpiryDate AS [Expiry Date], DATEDIFF(DAY, b.ExpiryDate, @Today) AS [Days Expired],
       CAST(b.AvailableQuantity * b.PurchasePrice AS DECIMAL(18,2)) AS [Cost Value]
FROM dbo.MedicineBatches b
JOIN dbo.Medicines m ON m.MedicineID = b.MedicineID
LEFT JOIN dbo.Suppliers s ON s.SupplierID = b.SupplierID
WHERE b.AvailableQuantity > 0 AND b.ExpiryDate <= @Today
ORDER BY b.ExpiryDate;";

    private const string ExpiringSql = @"
SELECT m.MedicineCode AS [Code], m.MedicineName AS [Medicine], b.BatchNumber AS [Batch No], ISNULL(s.CompanyName, '-') AS [Supplier],
       b.AvailableQuantity AS [Qty], b.ExpiryDate AS [Expiry Date], DATEDIFF(DAY, @Today, b.ExpiryDate) AS [Days Left],
       CAST(b.AvailableQuantity * b.SellingPrice AS DECIMAL(18,2)) AS [Retail Value]
FROM dbo.MedicineBatches b
JOIN dbo.Medicines m ON m.MedicineID = b.MedicineID
LEFT JOIN dbo.Suppliers s ON s.SupplierID = b.SupplierID
WHERE b.AvailableQuantity > 0 AND b.ExpiryDate > @Today AND b.ExpiryDate <= DATEADD(DAY, @Days, @Today)
ORDER BY b.ExpiryDate;";

    private const string PurchasesSql = @"
SELECT p.PurchaseNumber AS [Purchase No], p.PurchaseDate AS [Date], s.CompanyName AS [Supplier], p.InvoiceNumber AS [Supplier Invoice],
       (SELECT COUNT(*) FROM dbo.PurchaseDetails d WHERE d.PurchaseID = p.PurchaseID) AS [Lines],
       (SELECT ISNULL(SUM(Quantity), 0) FROM dbo.PurchaseDetails d WHERE d.PurchaseID = p.PurchaseID) AS [Units],
       p.Status AS [Status], p.TotalAmount AS [Total]
FROM dbo.Purchases p
JOIN dbo.Suppliers s ON s.SupplierID = p.SupplierID
WHERE p.PurchaseDate >= @From AND p.PurchaseDate <= @To
ORDER BY p.PurchaseDate, p.PurchaseID;";

    private const string SuppliersSql = @"
SELECT s.SupplierCode AS [Code], s.CompanyName AS [Company], s.ContactPerson AS [Contact], s.Phone AS [Phone], ISNULL(s.Email, '') AS [Email],
       (SELECT COUNT(*) FROM dbo.Purchases p WHERE p.SupplierID = s.SupplierID AND p.PurchaseDate >= @From AND p.PurchaseDate <= @To) AS [Orders],
       (SELECT ISNULL(SUM(p.TotalAmount), 0) FROM dbo.Purchases p
         WHERE p.SupplierID = s.SupplierID AND p.Status = 'Received' AND p.PurchaseDate >= @From AND p.PurchaseDate <= @To) AS [Received Value],
       (SELECT COUNT(*) FROM dbo.MedicineBatches b WHERE b.SupplierID = s.SupplierID AND b.AvailableQuantity > 0) AS [Batches In Stock],
       CASE WHEN s.IsActive = 1 THEN 'Active' ELSE 'Inactive' END AS [Status]
FROM dbo.Suppliers s
ORDER BY s.CompanyName;";

    private const string RevenueSql = @"
SELECT CAST(s.SaleDate AS DATE) AS [Date], COUNT(*) AS [Transactions], SUM(s.SubTotal) AS [Gross Sales],
       SUM(s.DiscountAmount) AS [Discounts], SUM(s.TotalAmount) AS [Net Revenue], SUM(ISNULL(c.Cost, 0)) AS [Cost of Goods],
       SUM(s.TotalAmount) - SUM(ISNULL(c.Cost, 0)) AS [Gross Profit]
FROM dbo.Sales s
OUTER APPLY (SELECT CAST(SUM(d.Quantity * d.UnitCost) AS DECIMAL(18,2)) AS Cost FROM dbo.SaleDetails d WHERE d.SaleID = s.SaleID) c
WHERE s.Status = 'Completed' AND s.SaleDate >= @From AND s.SaleDate < @ToExclusive
GROUP BY CAST(s.SaleDate AS DATE)
ORDER BY [Date];";

    private const string AuditSql = @"
SELECT TOP 1000 a.CreatedAt AS [Date & Time], ISNULL(u.Username, 'system') AS [User], a.Action AS [Action],
       a.EntityName AS [Entity], ISNULL(a.EntityID, '') AS [Record], ISNULL(a.Details, '') AS [Details]
FROM dbo.AuditLogs a
LEFT JOIN dbo.Users u ON u.UserID = a.UserID
WHERE a.CreatedAt >= @From AND a.CreatedAt < @ToExclusive
ORDER BY a.CreatedAt DESC;";

    public ReportRepository(IDbConnectionFactory factory) : base(factory) { }

    public Task<DataTable> GetReportDataAsync(ReportType type, DateTime from, DateTime to, int expiryAlertDays)
    {
        var p = new (string, object?)[]
        {
            ("@From", from.Date), ("@To", to.Date), ("@ToExclusive", to.Date.AddDays(1)),
            ("@Today", DateTime.Today), ("@Days", expiryAlertDays)
        };

        return type switch
        {
            ReportType.DailySales or ReportType.WeeklySales or ReportType.MonthlySales or ReportType.CustomSales
                => QueryTableAsync(SalesSql, CommandType.Text, p),
            ReportType.MedicineInventory => QueryTableAsync(string.Format(InventorySql, "", "MedicineName"), CommandType.Text, p),
            ReportType.LowStock => QueryTableAsync(string.Format(InventorySql, "AND SellableStock <= ReorderLevel", "SellableStock, MedicineName"), CommandType.Text, p),
            ReportType.ExpiredMedicines => QueryTableAsync(ExpiredSql, CommandType.Text, p),
            ReportType.ExpiringSoon => QueryTableAsync(ExpiringSql, CommandType.Text, p),
            ReportType.Purchases => QueryTableAsync(PurchasesSql, CommandType.Text, p),
            ReportType.Suppliers => QueryTableAsync(SuppliersSql, CommandType.Text, p),
            ReportType.Revenue => QueryTableAsync(RevenueSql, CommandType.Text, p),
            ReportType.ProfitAndLoss => QueryTableAsync("dbo.sp_GetProfitLossSummary", CommandType.StoredProcedure, ("@FromDate", from.Date), ("@ToDate", to.Date)),
            ReportType.AuditLog => QueryTableAsync(AuditSql, CommandType.Text, p),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown report type.")
        };
    }
}
