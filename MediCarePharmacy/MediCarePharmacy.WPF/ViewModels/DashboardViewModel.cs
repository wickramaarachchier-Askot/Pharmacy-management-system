using System.Collections.ObjectModel;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Services;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using SkiaSharp;

namespace MediCarePharmacy.WPF.ViewModels;

public sealed class DashboardViewModel : PageViewModel
{
    private static readonly SKColor Navy = SKColor.Parse("#173B69");
    private static readonly SKColor Blue = SKColor.Parse("#2D7DD2");
    private static readonly SKColor Green = SKColor.Parse("#2E9E5B");
    private static readonly SKColor Orange = SKColor.Parse("#F08C00");
    private static readonly SKColor Red = SKColor.Parse("#D64545");
    private static readonly SKColor Grey = SKColor.Parse("#6B7280");
    private static readonly SKColor GridLine = SKColor.Parse("#E5E7EB");

    private readonly IDashboardService _dashboard;
    private readonly ISettingsService _settings;
    private DashboardSummary _summary = new();
    private StockSummary _stock = new();
    private ISeries[] _dailySeries = Array.Empty<ISeries>();
    private ISeries[] _monthlySeries = Array.Empty<ISeries>();
    private ISeries[] _stockSeries = Array.Empty<ISeries>();
    private Axis[] _dailyXAxes = { new() };
    private Axis[] _monthlyXAxes = { new() };
    private decimal _last7DaysTotal;

    public DashboardViewModel(ViewModelServices ui, IDashboardService dashboard, ISettingsService settings) : base(ui)
    {
        _dashboard = dashboard;
        _settings = settings;
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        YAxes = new[]
        {
            new Axis
            {
                MinLimit = 0,
                TextSize = 11,
                LabelsPaint = new SolidColorPaint(Grey),
                SeparatorsPaint = new SolidColorPaint(GridLine) { StrokeThickness = 1 },
                Labeler = v => v >= 1_000_000 ? $"{v / 1_000_000:0.#}M" : v >= 1000 ? $"{v / 1000:0.#}k" : $"{v:0}"
            }
        };
    }

    public override string Title => "Dashboard";
    public override string Subtitle => $"Welcome back, {Ui.Session.CurrentUser?.FullName}. Here is today's overview.";

    public DashboardSummary Summary { get => _summary; private set => SetProperty(ref _summary, value); }
    public StockSummary Stock { get => _stock; private set => SetProperty(ref _stock, value); }
    public decimal Last7DaysTotal { get => _last7DaysTotal; private set => SetProperty(ref _last7DaysTotal, value); }
    public int ExpiryAlertDays => _settings.Current.ExpiryAlertDays;
    public bool ShowLowStockAlerts => _settings.Current.LowStockAlertEnabled;

    public ISeries[] DailySeries { get => _dailySeries; private set => SetProperty(ref _dailySeries, value); }
    public ISeries[] MonthlySeries { get => _monthlySeries; private set => SetProperty(ref _monthlySeries, value); }
    public ISeries[] StockSeries { get => _stockSeries; private set => SetProperty(ref _stockSeries, value); }
    public Axis[] DailyXAxes { get => _dailyXAxes; private set => SetProperty(ref _dailyXAxes, value); }
    public Axis[] MonthlyXAxes { get => _monthlyXAxes; private set => SetProperty(ref _monthlyXAxes, value); }
    public Axis[] YAxes { get; }

    public ObservableCollection<Sale> RecentSales { get; } = new();
    public ObservableCollection<StockAlert> LowStock { get; } = new();
    public ObservableCollection<MedicineBatch> ExpiryAlerts { get; } = new();

    public ICommand RefreshCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        Summary = await _dashboard.GetSummaryAsync();
        Stock = await _dashboard.GetStockSummaryAsync();

        var daily = await _dashboard.GetDailySalesAsync(14);
        var monthly = await _dashboard.GetMonthlySalesAsync(12);
        Last7DaysTotal = daily.TakeLast(7).Sum(d => d.Total);

        DailySeries = new ISeries[]
        {
            new ColumnSeries<double>
            {
                Name = $"Sales ({CurrencyFormatter.Code})",
                Values = daily.Select(d => (double)d.Total).ToArray(),
                Fill = new SolidColorPaint(Blue),
                MaxBarWidth = 26
            }
        };
        DailyXAxes = new[] { LabelAxis(daily.Select(d => d.Label).ToArray()) };

        MonthlySeries = new ISeries[]
        {
            new LineSeries<double>
            {
                Name = $"Revenue ({CurrencyFormatter.Code})",
                Values = monthly.Select(m => (double)m.Total).ToArray(),
                Stroke = new SolidColorPaint(Navy) { StrokeThickness = 3 },
                Fill = new SolidColorPaint(Blue.WithAlpha(40)),
                GeometrySize = 8,
                GeometryStroke = new SolidColorPaint(Navy) { StrokeThickness = 2 },
                GeometryFill = new SolidColorPaint(SKColors.White),
                LineSmoothness = 0.4
            }
        };
        MonthlyXAxes = new[] { LabelAxis(monthly.Select(m => m.Label).ToArray()) };

        StockSeries = new ISeries[]
        {
            Slice("In stock", Stock.InStock, Green),
            Slice("Low stock", Stock.LowStock, Orange),
            Slice("Out of stock", Stock.OutOfStock, Red)
        };

        Replace(RecentSales, await _dashboard.GetRecentSalesAsync(10));
        Replace(LowStock, (await _dashboard.GetLowStockAsync()).Take(8));
        Replace(ExpiryAlerts, (await _dashboard.GetExpiryAlertsAsync()).Take(8));
        OnPropertyChanged(nameof(ExpiryAlertDays));
        OnPropertyChanged(nameof(ShowLowStockAlerts));
    }

    private static Axis LabelAxis(string[] labels) => new()
    {
        Labels = labels,
        TextSize = 11,
        LabelsPaint = new SolidColorPaint(Grey)
    };

    private static ISeries Slice(string name, int value, SKColor color) => new PieSeries<int>
    {
        Name = name,
        Values = new[] { value },
        Fill = new SolidColorPaint(color),
        InnerRadius = 55
    };

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items) target.Add(item);
    }
}
