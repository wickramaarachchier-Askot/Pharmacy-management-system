using System.Collections.ObjectModel;
using System.Windows.Input;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.WPF.Helpers;

namespace MediCarePharmacy.WPF.ViewModels;

public sealed class BatchesViewModel : PageViewModel
{
    private readonly IInventoryService _inventory;
    private readonly ISupplierService _suppliers;
    private readonly ISettingsService _settings;
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(300));

    private string _searchText = string.Empty;
    private BatchStatusFilter _statusFilter = BatchStatusFilter.All;
    private MedicineBatch? _selected;
    private StockSummary _summary = new();
    private int _expiringCount;
    private int _expiredCount;

    private int _editId;
    private int _medicineId;
    private string _batchNumber = string.Empty;
    private int _supplierId;
    private decimal _purchasePrice;
    private decimal _sellingPrice;
    private int _availableQuantity;
    private DateTime? _manufacturingDate = DateTime.Today.AddMonths(-1);
    private DateTime? _expiryDate = DateTime.Today.AddYears(2);
    private string? _adjustmentReason;

    public BatchesViewModel(ViewModelServices ui, IInventoryService inventory, ISupplierService suppliers, ISettingsService settings) : base(ui)
    {
        _inventory = inventory;
        _suppliers = suppliers;
        _settings = settings;
        NewCommand = new RelayCommand(StartNew);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
    }

    public override string Title => "Inventory & Batches";
    public override string Subtitle => "Batch-level stock, expiry tracking and stock alerts";

    public ObservableCollection<MedicineBatch> Batches { get; } = new();
    public ObservableCollection<Medicine> Medicines { get; } = new();
    public ObservableCollection<Supplier> Suppliers { get; } = new();
    public IReadOnlyList<Option<BatchStatusFilter>> StatusFilters { get; } = new[]
    {
        new Option<BatchStatusFilter>(BatchStatusFilter.All, "All batches"),
        new Option<BatchStatusFilter>(BatchStatusFilter.InStock, "In stock (sellable)"),
        new Option<BatchStatusFilter>(BatchStatusFilter.LowStock, "Low-stock medicines"),
        new Option<BatchStatusFilter>(BatchStatusFilter.ExpiringSoon, "Expiring soon"),
        new Option<BatchStatusFilter>(BatchStatusFilter.Expired, "Expired (with stock)"),
        new Option<BatchStatusFilter>(BatchStatusFilter.OutOfStock, "Out of stock")
    };

    public StockSummary Summary { get => _summary; private set => SetProperty(ref _summary, value); }
    public int ExpiringCount { get => _expiringCount; private set => SetProperty(ref _expiringCount, value); }
    public int ExpiredCount { get => _expiredCount; private set => SetProperty(ref _expiredCount, value); }
    public int ExpiryAlertDays => _settings.Current.ExpiryAlertDays;

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _debouncer.Run(() => RunAsync(ReloadAsync)); }
    }

    public BatchStatusFilter StatusFilter
    {
        get => _statusFilter;
        set { if (SetProperty(ref _statusFilter, value)) _ = RunAsync(ReloadAsync); }
    }

    public MedicineBatch? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value) || value is null) return;
            ClearAllErrors();
            _editId = value.BatchId;
            MedicineId = value.MedicineId;
            BatchNumber = value.BatchNumber;
            SupplierId = value.SupplierId ?? 0;
            PurchasePrice = value.PurchasePrice;
            SellingPrice = value.SellingPrice;
            AvailableQuantity = value.AvailableQuantity;
            ManufacturingDate = value.ManufacturingDate;
            ExpiryDate = value.ExpiryDate;
            AdjustmentReason = null;
            RaiseFormState();
        }
    }

    public bool IsEditing => _editId != 0;
    public bool IsNew => !IsEditing;
    public string FormTitle => IsEditing ? "Update batch / adjust stock" : "Add new batch (opening stock)";

    public int MedicineId
    {
        get => _medicineId;
        set
        {
            if (!SetProperty(ref _medicineId, value) || IsEditing) return;
            // Default prices for a new batch come from the medicine master record.
            if (Medicines.FirstOrDefault(m => m.MedicineId == value) is { } m)
            {
                PurchasePrice = m.PurchasePrice;
                SellingPrice = m.SellingPrice;
            }
        }
    }

    public string BatchNumber { get => _batchNumber; set => SetProperty(ref _batchNumber, value); }
    public int SupplierId { get => _supplierId; set => SetProperty(ref _supplierId, value); }
    public decimal PurchasePrice { get => _purchasePrice; set => SetProperty(ref _purchasePrice, value); }
    public decimal SellingPrice { get => _sellingPrice; set => SetProperty(ref _sellingPrice, value); }
    public int AvailableQuantity { get => _availableQuantity; set => SetProperty(ref _availableQuantity, value); }
    public DateTime? ManufacturingDate { get => _manufacturingDate; set => SetProperty(ref _manufacturingDate, value); }
    public DateTime? ExpiryDate { get => _expiryDate; set => SetProperty(ref _expiryDate, value); }
    public string? AdjustmentReason { get => _adjustmentReason; set => SetProperty(ref _adjustmentReason, value); }

    public ICommand NewCommand { get; }
    public ICommand SaveCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        Medicines.Clear();
        foreach (var m in await _inventory.GetMedicinesForSelectionAsync()) Medicines.Add(m);
        Suppliers.Clear();
        Suppliers.Add(new Supplier { SupplierId = 0, CompanyName = "(No supplier / opening stock)" });
        foreach (var s in await _suppliers.GetAllAsync(null, activeOnly: true)) Suppliers.Add(s);
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        var id = Selected?.BatchId;
        Batches.Clear();
        foreach (var b in await _inventory.GetBatchesAsync(new BatchFilter { Search = SearchText, Status = StatusFilter }))
            Batches.Add(b);
        _selected = id is null ? null : Batches.FirstOrDefault(b => b.BatchId == id);
        OnPropertyChanged(nameof(Selected));

        Summary = await _inventory.GetStockSummaryAsync();
        var alerts = await _inventory.GetExpiryAlertsAsync("ALL");
        ExpiredCount = alerts.Count(a => a.IsExpired);
        ExpiringCount = alerts.Count - ExpiredCount;
        OnPropertyChanged(nameof(ExpiryAlertDays));
    }

    private void StartNew()
    {
        _selected = null;
        OnPropertyChanged(nameof(Selected));
        _editId = 0;
        _medicineId = 0;
        OnPropertyChanged(nameof(MedicineId));
        BatchNumber = string.Empty;
        SupplierId = 0;
        PurchasePrice = SellingPrice = 0;
        AvailableQuantity = 0;
        ManufacturingDate = DateTime.Today.AddMonths(-1);
        ExpiryDate = DateTime.Today.AddYears(2);
        AdjustmentReason = null;
        RaiseFormState();
        ClearAllErrors();
    }

    private void RaiseFormState()
    {
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(IsNew));
        OnPropertyChanged(nameof(FormTitle));
    }

    private Task SaveAsync()
    {
        ClearAllErrors();
        var wasNew = IsNew;
        return RunAsync(async () =>
        {
            if (ManufacturingDate is null || ExpiryDate is null)
            {
                SetErrors(new Dictionary<string, string>
                {
                    [ManufacturingDate is null ? nameof(ManufacturingDate) : nameof(ExpiryDate)] = "Select a valid date."
                });
                return;
            }

            var saved = await _inventory.SaveBatchAsync(new MedicineBatch
            {
                BatchId = _editId,
                MedicineId = MedicineId,
                BatchNumber = BatchNumber,
                SupplierId = SupplierId == 0 ? null : SupplierId,
                PurchasePrice = PurchasePrice,
                SellingPrice = SellingPrice,
                AvailableQuantity = AvailableQuantity,
                ManufacturingDate = ManufacturingDate.Value,
                ExpiryDate = ExpiryDate.Value
            }, AdjustmentReason);

            _editId = saved.BatchId;
            await ReloadAsync();
            Selected = Batches.FirstOrDefault(b => b.BatchId == saved.BatchId);
            RaiseFormState();
            Ui.Notifications.Success(wasNew ? "Batch added to inventory." : "Batch updated.");
        });
    }
}
