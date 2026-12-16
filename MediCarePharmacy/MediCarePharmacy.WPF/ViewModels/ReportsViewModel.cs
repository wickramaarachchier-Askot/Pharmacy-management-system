using System.IO;
using System.Collections.ObjectModel;
using System.Data;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Business.Services;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.WPF.Helpers;
using MediCarePharmacy.WPF.Services;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.WPF.ViewModels;

public sealed record ReportOption(ReportType Type, string Title, string Description, PackIconKind Icon);

public sealed class ReportsViewModel : PageViewModel
{
    private static readonly Dictionary<ReportType, (string Description, PackIconKind Icon)> Info = new()
    {
        [ReportType.DailySales] = ("All sales on the selected day", PackIconKind.CalendarToday),
        [ReportType.WeeklySales] = ("Sales for the 7 days ending on the selected day", PackIconKind.CalendarWeek),
        [ReportType.MonthlySales] = ("Sales for the month of the selected day", PackIconKind.CalendarMonth),
        [ReportType.CustomSales] = ("Sales for any date range", PackIconKind.CalendarRange),
        [ReportType.Revenue] = ("Daily revenue, discounts, cost and gross profit", PackIconKind.ChartLine),
        [ReportType.ProfitAndLoss] = ("Profit and loss summary for a period", PackIconKind.ScaleBalance),
        [ReportType.MedicineInventory] = ("Current stock of every active medicine", PackIconKind.PackageVariantClosed),
        [ReportType.LowStock] = ("Medicines at or below their reorder level", PackIconKind.AlertCircle),
        [ReportType.ExpiredMedicines] = ("Expired batches that still hold stock", PackIconKind.CalendarRemove),
        [ReportType.ExpiringSoon] = ("Batches expiring within the alert period", PackIconKind.CalendarAlert),
        [ReportType.Purchases] = ("Purchase orders in a date range", PackIconKind.ClipboardList),
        [ReportType.Suppliers] = ("Supplier list with orders and received value", PackIconKind.TruckDelivery),
        [ReportType.AuditLog] = ("User activity and system changes", PackIconKind.History)
    };

    private readonly IReportService _reports;
    private readonly IPdfExportService _pdf;
    private readonly IPrintService _print;
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(250));

    private ReportOption? _selectedReport;
    private DateTime? _fromDate = DateTime.Today.AddDays(-30);
    private DateTime? _toDate = DateTime.Today;
    private ReportTable? _report;
    private DataView? _reportView;
    private string _searchText = string.Empty;

    public ReportsViewModel(ViewModelServices ui, IReportService reports, IPdfExportService pdf, IPrintService print) : base(ui)
    {
        _reports = reports;
        _pdf = pdf;
        _print = print;
        GenerateCommand = new AsyncRelayCommand(() => RunAsync(GenerateAsync), () => SelectedReport is not null);
        ExportPdfCommand = new AsyncRelayCommand(ExportPdfAsync, () => _report is not null);
        PrintCommand = new RelayCommand(Print, () => _report is not null);
    }

    public override string Title => "Reports";
    public override string Subtitle => "Live reports from the database with preview, PDF export and printing";

    public ObservableCollection<ReportOption> AvailableReports { get; } = new();
    public ObservableCollection<KeyValuePair<string, string>> SummaryItems { get; } = new();

    public ReportOption? SelectedReport
    {
        get => _selectedReport;
        set
        {
            if (!SetProperty(ref _selectedReport, value)) return;
            OnPropertyChanged(nameof(ShowDateRange));
            OnPropertyChanged(nameof(ShowSingleDate));
            OnPropertyChanged(nameof(ShowNoDate));
            if (value is not null) _ = RunAsync(GenerateAsync);
        }
    }

    public bool ShowSingleDate => SelectedReport?.Type is ReportType.DailySales or ReportType.WeeklySales or ReportType.MonthlySales;
    public bool ShowDateRange => SelectedReport is not null && _reports.UsesDateRange(SelectedReport.Type) && !ShowSingleDate;
    public bool ShowNoDate => SelectedReport is not null && !_reports.UsesDateRange(SelectedReport.Type);

    public DateTime? FromDate { get => _fromDate; set => SetProperty(ref _fromDate, value); }
    public DateTime? ToDate { get => _toDate; set => SetProperty(ref _toDate, value); }

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _debouncer.Run(() => { ApplyFilter(); return Task.CompletedTask; }); }
    }

    public DataView? ReportView { get => _reportView; private set => SetProperty(ref _reportView, value); }
    public string ReportTitle => _report?.Title ?? "Select a report";
    public string ReportSubtitle => _report is null ? "Choose a report on the left to preview it." : $"{_report.Subtitle}  •  generated {_report.GeneratedAt:yyyy-MM-dd HH:mm}";
    public int VisibleRows => ReportView?.Count ?? 0;

    public ICommand GenerateCommand { get; }
    public ICommand ExportPdfCommand { get; }
    public ICommand PrintCommand { get; }

    protected override Task LoadCoreAsync()
    {
        AvailableReports.Clear();
        foreach (var type in _reports.GetAvailableReports())
        {
            var (description, icon) = Info[type];
            AvailableReports.Add(new ReportOption(type, ReportService.TitleOf(type), description, icon));
        }
        return Task.CompletedTask;
    }

    private async Task GenerateAsync()
    {
        if (SelectedReport is null) return;
        var to = ToDate ?? DateTime.Today;
        var from = FromDate ?? to;
        _report = await _reports.GenerateAsync(SelectedReport.Type, from, to);
        SearchText = string.Empty;
        ApplyFilter();
        OnPropertyChanged(nameof(ReportTitle));
        OnPropertyChanged(nameof(ReportSubtitle));
        SummaryItems.Clear();
        foreach (var item in _report.Summary) SummaryItems.Add(item);
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Builds a typed DataTable for the preview grid (sortable by clicking headers) and applies the search box.</summary>
    private void ApplyFilter()
    {
        if (_report is null)
        {
            ReportView = null;
            return;
        }

        var table = new DataTable();
        for (var i = 0; i < _report.Columns.Count; i++)
        {
            var column = _report.Columns[i];
            var type = _report.Rows.Select(r => r[i]).FirstOrDefault(v => v is not null)?.GetType() ?? typeof(string);
            table.Columns.Add(column.Header, type);
        }

        var term = SearchText.Trim();
        foreach (var row in FilteredRows(term))
            table.Rows.Add(row.Select(v => v ?? DBNull.Value).ToArray());

        ReportView = table.DefaultView;
        OnPropertyChanged(nameof(VisibleRows));
    }

    private IEnumerable<object?[]> FilteredRows(string term)
    {
        if (_report is null) return Enumerable.Empty<object?[]>();
        if (term.Length == 0) return _report.Rows;
        return _report.Rows.Where(r => r.Select((v, i) => ReportTable.FormatValue(v, _report.Columns[i].Kind))
            .Any(text => text.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The report as currently filtered on screen (used for PDF and printing).</summary>
    private ReportTable CurrentReport()
    {
        var report = _report!;
        var term = SearchText.Trim();
        if (term.Length == 0) return report;
        return new ReportTable
        {
            Type = report.Type,
            Title = report.Title,
            Subtitle = $"{report.Subtitle}  (filtered: \"{term}\")",
            GeneratedAt = report.GeneratedAt,
            GeneratedBy = report.GeneratedBy,
            Columns = report.Columns,
            Rows = FilteredRows(term).ToList(),
            Summary = report.Summary
        };
    }

    private Task ExportPdfAsync() => RunAsync(async () =>
    {
        if (_report is null) return;
        var report = CurrentReport();
        var safeName = string.Concat(report.Title.Split(Path.GetInvalidFileNameChars())).Replace(' ', '-').Replace("&", "and");
        var path = Ui.Dialogs.SaveFile($"{safeName}-{DateTime.Now:yyyyMMdd-HHmm}.pdf", "PDF document (*.pdf)|*.pdf");
        if (path is null) return;
        await Task.Run(() => _pdf.ExportReport(report, path));
        Ui.Notifications.Success("PDF report exported.");
        if (Ui.Dialogs.Confirm($"The report was saved to:\n{path}\n\nOpen it now?", "PDF exported")) Ui.Dialogs.OpenWithShell(path);
    });

    private void Print()
    {
        if (_report is null) return;
        try
        {
            if (_print.PrintReport(CurrentReport())) Ui.Notifications.Success("Report sent to the printer.");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Printing report failed");
            Ui.Dialogs.ShowError("The report could not be printed. Check the printer and try again.");
        }
    }
}
