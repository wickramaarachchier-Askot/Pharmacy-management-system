namespace MediCarePharmacy.Models.DTOs;

public class DashboardSummary
{
    public int TotalMedicines { get; set; }
    public int TotalCategories { get; set; }
    public int TotalSuppliers { get; set; }
    public int TotalCustomers { get; set; }
    public decimal TodaySales { get; set; }
    public int TodayTransactions { get; set; }
    public decimal MonthlyRevenue { get; set; }
    public int LowStockCount { get; set; }
    public int ExpiringCount { get; set; }
    public int ExpiredCount { get; set; }
}

/// <summary>One point of a sales chart (a day or a month).</summary>
public class SalesPoint
{
    public DateTime Period { get; set; }
    public string Label { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int Transactions { get; set; }
}

public class StockAlert
{
    public int MedicineId { get; set; }
    public string MedicineCode { get; set; } = string.Empty;
    public string MedicineName { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string Manufacturer { get; set; } = string.Empty;
    public int SellableStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ExpiredStock { get; set; }
    public string Severity => SellableStock == 0 ? "Out of stock" : "Low stock";
}

public class StockSummary
{
    public int ActiveMedicines { get; set; }
    public int InStock { get; set; }
    public int LowStock { get; set; }
    public int OutOfStock { get; set; }
    public int TotalUnits { get; set; }
    public decimal StockCostValue { get; set; }
    public decimal StockRetailValue { get; set; }
}
