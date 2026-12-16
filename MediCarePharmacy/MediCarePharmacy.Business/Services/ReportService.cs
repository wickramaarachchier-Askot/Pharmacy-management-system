using System.Data;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;
using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Business.Services;

public sealed class ReportService : IReportService
{
    private static readonly Dictionary<ReportType, (string Title, Permission Permission)> Catalog = new()
    {
        [ReportType.DailySales] = ("Daily Sales Report", Permission.ViewSalesReports),
        [ReportType.WeeklySales] = ("Weekly Sales Report", Permission.ViewSalesReports),
        [ReportType.MonthlySales] = ("Monthly Sales Report", Permission.ViewSalesReports),
        [ReportType.CustomSales] = ("Sales Report (Custom Range)", Permission.ViewSalesReports),
        [ReportType.MedicineInventory] = ("Medicine Inventory Report", Permission.ViewInventoryReports),
        [ReportType.LowStock] = ("Low Stock Report", Permission.ViewInventoryReports),
        [ReportType.ExpiredMedicines] = ("Expired Medicine Report", Permission.ViewInventoryReports),
        [ReportType.ExpiringSoon] = ("Expiring Soon Report", Permission.ViewInventoryReports),
        [ReportType.Purchases] = ("Purchase Report", Permission.ViewInventoryReports),
        [ReportType.Suppliers] = ("Supplier Report", Permission.ViewInventoryReports),
        [ReportType.Revenue] = ("Revenue Report", Permission.ViewSalesReports),
        [ReportType.ProfitAndLoss] = ("Profit & Loss Summary", Permission.ViewSalesReports),
        [ReportType.AuditLog] = ("Audit Log", Permission.ViewAuditLogs)
    };

    private static readonly HashSet<string> SummableIntegerColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "Items", "Transactions", "Qty", "Stock", "Expired Qty", "Lines", "Units", "Orders"
    };

    private readonly IReportRepository _repo;
    private readonly IAuthorizationService _auth;
    private readonly ISessionService _session;
    private readonly ISettingsService _settings;
    private readonly IClock _clock;

    public ReportService(IReportRepository repo, IAuthorizationService auth, ISessionService session, ISettingsService settings, IClock clock)
    {
        _repo = repo;
        _auth = auth;
        _session = session;
        _settings = settings;
        _clock = clock;
    }

    public static string TitleOf(ReportType type) => Catalog[type].Title;

    public IReadOnlyList<ReportType> GetAvailableReports()
        => Catalog.Where(c => _auth.HasPermission(c.Value.Permission)).Select(c => c.Key).ToList();

    public bool UsesDateRange(ReportType type) => type is not (ReportType.MedicineInventory or ReportType.LowStock
        or ReportType.ExpiredMedicines or ReportType.ExpiringSoon);

    /// <summary>Daily = selected day; Weekly = 7 days ending on the selected day; Monthly = calendar month of the selected day.</summary>
    public (DateTime From, DateTime To) ResolveRange(ReportType type, DateTime from, DateTime to) => type switch
    {
        ReportType.DailySales => (to.Date, to.Date),
        ReportType.WeeklySales => (to.Date.AddDays(-6), to.Date),
        ReportType.MonthlySales => (new DateTime(to.Year, to.Month, 1), new DateTime(to.Year, to.Month, 1).AddMonths(1).AddDays(-1)),
        _ => (from.Date, to.Date)
    };

    public async Task<ReportTable> GenerateAsync(ReportType type, DateTime from, DateTime to)
    {
        if (!Catalog.TryGetValue(type, out var info))
            throw new BusinessRuleException("Unknown report.");
        _auth.Demand(info.Permission);

        (from, to) = ResolveRange(type, from, to);
        if (UsesDateRange(type))
        {
            if (from > to) throw new BusinessRuleException("The 'From' date must be on or before the 'To' date.");
            if ((to - from).TotalDays > 366 * 3) throw new BusinessRuleException("Please select a date range of 3 years or less.");
        }

        var data = await _repo.GetReportDataAsync(type, from, to, _settings.Current.ExpiryAlertDays);
        var report = type == ReportType.ProfitAndLoss ? BuildProfitAndLoss(data) : BuildTable(data);

        report.Type = type;
        report.Title = info.Title;
        report.GeneratedAt = _clock.Now;
        report.GeneratedBy = _session.CurrentUser?.FullName ?? "System";
        report.Subtitle = type switch
        {
            ReportType.ExpiringSoon => $"Batches expiring within {_settings.Current.ExpiryAlertDays} days (as of {_clock.Today:yyyy-MM-dd})",
            ReportType.MedicineInventory or ReportType.LowStock or ReportType.ExpiredMedicines => $"As of {_clock.Today:yyyy-MM-dd}",
            _ when from == to => $"Date: {from:yyyy-MM-dd}",
            _ => $"Period: {from:yyyy-MM-dd} to {to:yyyy-MM-dd}"
        };
        return report;
    }

    private ReportTable BuildTable(DataTable data)
    {
        var report = new ReportTable();
        foreach (DataColumn col in data.Columns)
        {
            var kind = Type.GetTypeCode(col.DataType) switch
            {
                TypeCode.Decimal or TypeCode.Double => ReportColumnKind.Money,
                TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64 => ReportColumnKind.Integer,
                TypeCode.DateTime => data.Rows.Cast<DataRow>().Any(r => r[col] is DateTime d && d.TimeOfDay != TimeSpan.Zero)
                    ? ReportColumnKind.DateTime : ReportColumnKind.Date,
                _ => ReportColumnKind.Text
            };
            var totals = kind == ReportColumnKind.Money
                ? !col.ColumnName.Contains("Price", StringComparison.OrdinalIgnoreCase)
                : kind == ReportColumnKind.Integer && SummableIntegerColumns.Contains(col.ColumnName);
            report.Columns.Add(new ReportColumn(col.ColumnName, kind, totals));
        }

        foreach (DataRow row in data.Rows)
            report.Rows.Add(row.ItemArray.Select(v => v is DBNull ? null : v).ToArray());

        report.Summary.Add(new("Records", report.Rows.Count.ToString("N0")));
        for (var i = 0; i < report.Columns.Count; i++)
        {
            var c = report.Columns[i];
            if (!c.IncludeInTotals) continue;
            var sum = report.Rows.Sum(r => r[i] is null ? 0m : Convert.ToDecimal(r[i]));
            report.Summary.Add(new($"Total {c.Header}", c.Kind == ReportColumnKind.Money ? CurrencyFormatter.Format(sum) : sum.ToString("N0")));
        }
        return report;
    }

    private static ReportTable BuildProfitAndLoss(DataTable data)
    {
        var row = data.Rows.Count > 0 ? data.Rows[0] : null;
        decimal Get(string col) => row is null || row[col] is DBNull ? 0m : Convert.ToDecimal(row[col]);

        var gross = Get("GrossSales");
        var discounts = Get("Discounts");
        var net = Get("NetSales");
        var cogs = Get("CostOfGoodsSold");
        var grossProfit = net - cogs;
        var expired = Get("ExpiredStockValue");
        var netProfit = grossProfit - expired;
        var margin = net == 0 ? 0 : Math.Round(grossProfit / net * 100, 2);

        var report = new ReportTable
        {
            Columns =
            {
                new ReportColumn("Item", ReportColumnKind.Text),
                new ReportColumn("Amount", ReportColumnKind.Money)
            }
        };
        void Add(string label, decimal value) => report.Rows.Add(new object?[] { label, value });

        Add("Gross sales", gross);
        Add("Less: discounts given", discounts);
        Add("Net sales (revenue)", net);
        Add("Less: cost of goods sold", cogs);
        Add("Gross profit", grossProfit);
        Add("Less: expired stock write-off (current)", expired);
        Add("Net profit (estimated)", netProfit);
        Add("Stock purchases received in period", Get("PurchasesReceived"));

        report.Summary.Add(new("Transactions", Get("Transactions").ToString("N0")));
        report.Summary.Add(new("Gross margin", $"{margin:0.##}%"));
        report.Summary.Add(new("Net profit", CurrencyFormatter.Format(netProfit)));
        return report;
    }
}
