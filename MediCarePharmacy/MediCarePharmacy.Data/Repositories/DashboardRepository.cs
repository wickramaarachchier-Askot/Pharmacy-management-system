using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;

namespace MediCarePharmacy.Data.Repositories;

public class DashboardRepository : RepositoryBase, IDashboardRepository
{
    public DashboardRepository(IDbConnectionFactory factory) : base(factory) { }

    public async Task<DashboardSummary> GetSummaryAsync(int expiryAlertDays)
    {
        var rows = await QueryProcAsync("dbo.sp_GetDashboardSummary", r => new DashboardSummary
        {
            TotalMedicines = r.Int("TotalMedicines"),
            TotalCategories = r.Int("TotalCategories"),
            TotalSuppliers = r.Int("TotalSuppliers"),
            TotalCustomers = r.Int("TotalCustomers"),
            TodaySales = r.Dec("TodaySales"),
            TodayTransactions = r.Int("TodayTransactions"),
            MonthlyRevenue = r.Dec("MonthlyRevenue"),
            LowStockCount = r.Int("LowStockCount"),
            ExpiringCount = r.Int("ExpiringCount"),
            ExpiredCount = r.Int("ExpiredCount")
        }, ("@ExpiryAlertDays", expiryAlertDays));
        return rows.FirstOrDefault() ?? new DashboardSummary();
    }

    public Task<List<SalesPoint>> GetDailySalesAsync(DateTime from, DateTime to)
        => QueryProcAsync("dbo.sp_GetDailySales", r =>
        {
            var day = r.Date("SaleDay");
            return new SalesPoint { Period = day, Label = day.ToString("dd MMM"), Total = r.Dec("Total"), Transactions = r.Int("Transactions") };
        }, ("@FromDate", from.Date), ("@ToDate", to.Date));

    public Task<List<SalesPoint>> GetMonthlySalesAsync(DateTime from)
        => QueryProcAsync("dbo.sp_GetMonthlySales", r =>
        {
            var month = new DateTime(r.Int("SaleYear"), r.Int("SaleMonth"), 1);
            return new SalesPoint { Period = month, Label = month.ToString("MMM yy"), Total = r.Dec("Total"), Transactions = r.Int("Transactions") };
        }, ("@FromDate", from.Date));
}
