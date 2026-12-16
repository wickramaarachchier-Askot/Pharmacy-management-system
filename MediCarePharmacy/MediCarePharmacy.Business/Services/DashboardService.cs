using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Data.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Interfaces;

namespace MediCarePharmacy.Business.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IDashboardRepository _dashboard;
    private readonly ISaleRepository _sales;
    private readonly IBatchRepository _batches;
    private readonly IAuthorizationService _auth;
    private readonly ISettingsService _settings;
    private readonly IClock _clock;

    public DashboardService(IDashboardRepository dashboard, ISaleRepository sales, IBatchRepository batches,
        IAuthorizationService auth, ISettingsService settings, IClock clock)
    {
        _dashboard = dashboard;
        _sales = sales;
        _batches = batches;
        _auth = auth;
        _settings = settings;
        _clock = clock;
    }

    public Task<DashboardSummary> GetSummaryAsync()
    {
        _auth.Demand(Permission.ViewDashboard);
        return _dashboard.GetSummaryAsync(_settings.Current.ExpiryAlertDays);
    }

    /// <summary>Daily totals for the last <paramref name="days"/> days, including days with no sales.</summary>
    public async Task<List<SalesPoint>> GetDailySalesAsync(int days)
    {
        _auth.Demand(Permission.ViewDashboard);
        var to = _clock.Today;
        var from = to.AddDays(-(days - 1));
        var data = (await _dashboard.GetDailySalesAsync(from, to)).ToDictionary(p => p.Period.Date);
        return Enumerable.Range(0, days)
            .Select(i => from.AddDays(i))
            .Select(d => data.TryGetValue(d, out var p) ? p : new SalesPoint { Period = d, Label = d.ToString("dd MMM") })
            .ToList();
    }

    /// <summary>Monthly totals for the last <paramref name="months"/> months, including months with no sales.</summary>
    public async Task<List<SalesPoint>> GetMonthlySalesAsync(int months)
    {
        _auth.Demand(Permission.ViewDashboard);
        var first = new DateTime(_clock.Today.Year, _clock.Today.Month, 1).AddMonths(-(months - 1));
        var data = (await _dashboard.GetMonthlySalesAsync(first)).ToDictionary(p => p.Period);
        return Enumerable.Range(0, months)
            .Select(i => first.AddMonths(i))
            .Select(m => data.TryGetValue(m, out var p) ? p : new SalesPoint { Period = m, Label = m.ToString("MMM yy") })
            .ToList();
    }

    public Task<List<Sale>> GetRecentSalesAsync(int count)
    {
        _auth.Demand(Permission.ViewDashboard);
        return _sales.GetRecentAsync(count);
    }

    public Task<List<StockAlert>> GetLowStockAsync()
    {
        _auth.Demand(Permission.ViewDashboard);
        return _batches.GetLowStockAsync();
    }

    public Task<List<MedicineBatch>> GetExpiryAlertsAsync()
    {
        _auth.Demand(Permission.ViewDashboard);
        return _batches.GetExpiryAlertsAsync(_settings.Current.ExpiryAlertDays, "ALL");
    }

    public Task<StockSummary> GetStockSummaryAsync()
    {
        _auth.Demand(Permission.ViewDashboard);
        return _batches.GetStockSummaryAsync();
    }
}
