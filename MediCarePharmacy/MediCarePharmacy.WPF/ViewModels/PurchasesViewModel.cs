using System.Collections.ObjectModel;
using System.Windows.Input;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;

namespace MediCarePharmacy.WPF.ViewModels;

/// <summary>One line of the purchase order being created.</summary>
public sealed class PurchaseLineViewModel : ObservableObject
{
    public int MedicineId { get; init; }
    public string MedicineCode { get; init; } = string.Empty;
    public string MedicineName { get; init; } = string.Empty;
    public string BatchNumber { get; init; } = string.Empty;
    public DateTime ManufacturingDate { get; init; }
    public DateTime ExpiryDate { get; init; }
    public int Quantity { get; init; }
    public decimal UnitCost { get; init; }
    public decimal SellingPrice { get; init; }
    public decimal LineTotal => Math.Round(Quantity * UnitCost, 2, MidpointRounding.AwayFromZero);
}

public sealed class PurchasesViewModel : PageViewModel
{
    private readonly IPurchaseService _purchases;
    private readonly ISupplierService _suppliers;

    // list filters
    private DateTime? _fromDate = DateTime.Today.AddMonths(-3);
    private DateTime? _toDate = DateTime.Today;
    private int _filterSupplierId;
    private string _filterStatus = "All";
    private Purchase? _selected;

    // new purchase order
    private int _supplierId;
    private string _invoiceNumber = string.Empty;
    private DateTime? _purchaseDate = DateTime.Today;
    private string? _notes;
    private bool _receiveImmediately = true;

    // line entry
    private int _lineMedicineId;
    private string _lineBatchNumber = string.Empty;
    private DateTime? _lineManufacturingDate = DateTime.Today.AddMonths(-1);
    private DateTime? _lineExpiryDate = DateTime.Today.AddYears(2);
    private int _lineQuantity = 1;
    private decimal _lineUnitCost;
    private decimal _lineSellingPrice;
    private PurchaseLineViewModel? _selectedLine;

    public PurchasesViewModel(ViewModelServices ui, IPurchaseService purchases, ISupplierService suppliers) : base(ui)
    {
        _purchases = purchases;
        _suppliers = suppliers;
        SearchCommand = new AsyncRelayCommand(() => RunAsync(ReloadAsync));
        AddLineCommand = new RelayCommand(AddLine);
        RemoveLineCommand = new RelayCommand(p => { if (p is PurchaseLineViewModel line) RemoveLine(line); });
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => Lines.Count > 0);
        ClearCommand = new RelayCommand(ResetOrder);
        ReceiveCommand = new AsyncRelayCommand(ReceiveAsync, () => Selected?.IsPending == true);
        CancelOrderCommand = new AsyncRelayCommand(CancelOrderAsync, () => Selected?.IsPending == true);
    }

    public override string Title => "Purchase Management";
    public override string Subtitle => "Create purchase orders and receive stock into inventory";

    public ObservableCollection<Purchase> Purchases { get; } = new();
    public ObservableCollection<PurchaseDetail> SelectedDetails { get; } = new();
    public ObservableCollection<Supplier> Suppliers { get; } = new();
    public ObservableCollection<Supplier> FilterSuppliers { get; } = new();
    public ObservableCollection<Medicine> Medicines { get; } = new();
    public ObservableCollection<PurchaseLineViewModel> Lines { get; } = new();
    public IReadOnlyList<string> Statuses { get; } = new[] { "All", "Pending", "Received", "Cancelled" };

    public DateTime? FromDate { get => _fromDate; set => SetProperty(ref _fromDate, value); }
    public DateTime? ToDate { get => _toDate; set => SetProperty(ref _toDate, value); }
    public int FilterSupplierId { get => _filterSupplierId; set { if (SetProperty(ref _filterSupplierId, value)) _ = RunAsync(ReloadAsync); } }
    public string FilterStatus { get => _filterStatus; set { if (SetProperty(ref _filterStatus, value ?? "All")) _ = RunAsync(ReloadAsync); } }

    public Purchase? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value)) _ = RunAsync(LoadSelectedDetailsAsync);
            OnPropertyChanged(nameof(HasSelection));
        }
    }

    public bool HasSelection => Selected is not null;

    public int SupplierId { get => _supplierId; set => SetProperty(ref _supplierId, value); }
    public string InvoiceNumber { get => _invoiceNumber; set => SetProperty(ref _invoiceNumber, value); }
    public DateTime? PurchaseDate { get => _purchaseDate; set => SetProperty(ref _purchaseDate, value); }
    public string? Notes { get => _notes; set => SetProperty(ref _notes, value); }
    public bool ReceiveImmediately { get => _receiveImmediately; set => SetProperty(ref _receiveImmediately, value); }

    public int LineMedicineId
    {
        get => _lineMedicineId;
        set
        {
            if (!SetProperty(ref _lineMedicineId, value)) return;
            if (Medicines.FirstOrDefault(m => m.MedicineId == value) is { } m)
            {
                LineUnitCost = m.PurchasePrice;
                LineSellingPrice = m.SellingPrice;
            }
        }
    }

    public string LineBatchNumber { get => _lineBatchNumber; set => SetProperty(ref _lineBatchNumber, value); }
    public DateTime? LineManufacturingDate { get => _lineManufacturingDate; set => SetProperty(ref _lineManufacturingDate, value); }
    public DateTime? LineExpiryDate { get => _lineExpiryDate; set => SetProperty(ref _lineExpiryDate, value); }
    public int LineQuantity { get => _lineQuantity; set => SetProperty(ref _lineQuantity, value); }
    public decimal LineUnitCost { get => _lineUnitCost; set => SetProperty(ref _lineUnitCost, value); }
    public decimal LineSellingPrice { get => _lineSellingPrice; set => SetProperty(ref _lineSellingPrice, value); }
    public PurchaseLineViewModel? SelectedLine { get => _selectedLine; set => SetProperty(ref _selectedLine, value); }

    public decimal OrderTotal => Lines.Sum(l => l.LineTotal);
    public int OrderUnits => Lines.Sum(l => l.Quantity);

    public ICommand SearchCommand { get; }
    public ICommand AddLineCommand { get; }
    public ICommand RemoveLineCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand ReceiveCommand { get; }
    public ICommand CancelOrderCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        var suppliers = await _suppliers.GetAllAsync(null, activeOnly: true);
        Suppliers.Clear();
        FilterSuppliers.Clear();
        FilterSuppliers.Add(new Supplier { SupplierId = 0, CompanyName = "All suppliers" });
        foreach (var s in suppliers)
        {
            Suppliers.Add(s);
            FilterSuppliers.Add(s);
        }

        Medicines.Clear();
        foreach (var m in await _purchases.GetMedicinesForPurchaseAsync()) Medicines.Add(m);

        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        var id = Selected?.PurchaseId;
        var list = await _purchases.GetAllAsync(new PurchaseFilter
        {
            From = FromDate ?? DateTime.Today.AddMonths(-3),
            To = ToDate ?? DateTime.Today,
            SupplierId = FilterSupplierId == 0 ? null : FilterSupplierId,
            Status = FilterStatus == "All" ? null : FilterStatus
        });
        Purchases.Clear();
        foreach (var p in list) Purchases.Add(p);
        _selected = id is null ? null : Purchases.FirstOrDefault(p => p.PurchaseId == id);
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(HasSelection));
        await LoadSelectedDetailsAsync();
    }

    private async Task LoadSelectedDetailsAsync()
    {
        SelectedDetails.Clear();
        if (Selected is null) return;
        var full = await _purchases.GetByIdAsync(Selected.PurchaseId);
        if (full is null) return;
        foreach (var d in full.Details) SelectedDetails.Add(d);
    }

    private void AddLine()
    {
        ClearAllErrors();
        var errors = new Dictionary<string, string>();
        var medicine = Medicines.FirstOrDefault(m => m.MedicineId == LineMedicineId);
        if (medicine is null) errors[nameof(LineMedicineId)] = "Select a medicine.";
        if (string.IsNullOrWhiteSpace(LineBatchNumber)) errors[nameof(LineBatchNumber)] = "Batch number is required.";
        if (LineQuantity <= 0) errors[nameof(LineQuantity)] = "Quantity must be a positive whole number.";
        if (LineUnitCost < 0) errors[nameof(LineUnitCost)] = "Cost cannot be negative.";
        if (LineSellingPrice < LineUnitCost) errors[nameof(LineSellingPrice)] = "Selling price cannot be lower than cost.";
        if (LineManufacturingDate is null || LineManufacturingDate > DateTime.Today) errors[nameof(LineManufacturingDate)] = "Enter a valid manufacturing date.";
        if (LineExpiryDate is null || LineExpiryDate <= DateTime.Today) errors[nameof(LineExpiryDate)] = "Expiry date must be in the future.";
        else if (LineManufacturingDate is not null && LineExpiryDate <= LineManufacturingDate) errors[nameof(LineExpiryDate)] = "Expiry must be after manufacturing date.";
        if (medicine is not null && Lines.Any(l => l.MedicineId == medicine.MedicineId &&
                                                   string.Equals(l.BatchNumber, LineBatchNumber.Trim(), StringComparison.OrdinalIgnoreCase)))
            errors[nameof(LineBatchNumber)] = "This batch is already in the order.";

        if (errors.Count > 0)
        {
            SetErrors(errors);
            return;
        }

        Lines.Add(new PurchaseLineViewModel
        {
            MedicineId = medicine!.MedicineId,
            MedicineCode = medicine.MedicineCode,
            MedicineName = medicine.MedicineName,
            BatchNumber = LineBatchNumber.Trim().ToUpperInvariant(),
            ManufacturingDate = LineManufacturingDate!.Value,
            ExpiryDate = LineExpiryDate!.Value,
            Quantity = LineQuantity,
            UnitCost = LineUnitCost,
            SellingPrice = LineSellingPrice
        });
        RaiseTotals();

        LineBatchNumber = string.Empty;
        LineQuantity = 1;
        ClearAllErrors();
    }

    private void RemoveLine(PurchaseLineViewModel line)
    {
        Lines.Remove(line);
        RaiseTotals();
    }

    private void RaiseTotals()
    {
        OnPropertyChanged(nameof(OrderTotal));
        OnPropertyChanged(nameof(OrderUnits));
        CommandManager.InvalidateRequerySuggested();
    }

    private void ResetOrder()
    {
        SupplierId = 0;
        InvoiceNumber = string.Empty;
        PurchaseDate = DateTime.Today;
        Notes = null;
        Lines.Clear();
        _lineMedicineId = 0;
        OnPropertyChanged(nameof(LineMedicineId));
        LineBatchNumber = string.Empty;
        LineQuantity = 1;
        LineUnitCost = LineSellingPrice = 0;
        RaiseTotals();
        ClearAllErrors();
    }

    private Task SaveAsync()
    {
        ClearAllErrors();
        return RunAsync(async () =>
        {
            var purchase = new Purchase
            {
                SupplierId = SupplierId,
                InvoiceNumber = InvoiceNumber,
                PurchaseDate = PurchaseDate ?? DateTime.Today,
                Notes = Notes,
                Details = Lines.Select(l => new PurchaseDetail
                {
                    MedicineId = l.MedicineId,
                    MedicineName = l.MedicineName,
                    BatchNumber = l.BatchNumber,
                    ManufacturingDate = l.ManufacturingDate,
                    ExpiryDate = l.ExpiryDate,
                    Quantity = l.Quantity,
                    UnitCost = l.UnitCost,
                    SellingPrice = l.SellingPrice
                }).ToList()
            };

            var created = await _purchases.CreateAsync(purchase);
            var message = $"Purchase order {created.PurchaseNumber} saved.";
            if (ReceiveImmediately)
            {
                await _purchases.ReceiveAsync(created.PurchaseId);
                message = $"Purchase {created.PurchaseNumber} saved and stock received into inventory.";
            }

            ResetOrder();
            await ReloadAsync();
            _selected = Purchases.FirstOrDefault(p => p.PurchaseId == created.PurchaseId);
            OnPropertyChanged(nameof(Selected));
            OnPropertyChanged(nameof(HasSelection));
            await LoadSelectedDetailsAsync();
            Ui.Notifications.Success(message);
        });
    }

    private Task ReceiveAsync()
    {
        if (Selected is not { } p) return Task.CompletedTask;
        if (!Ui.Dialogs.Confirm($"Confirm delivery of {p.PurchaseNumber} from {p.SupplierName}?\nAll items will be added to inventory.", "Receive purchase"))
            return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await _purchases.ReceiveAsync(p.PurchaseId);
            await ReloadAsync();
        }, "Purchase received - inventory updated.");
    }

    private Task CancelOrderAsync()
    {
        if (Selected is not { } p) return Task.CompletedTask;
        if (!Ui.Dialogs.Confirm($"Cancel purchase order {p.PurchaseNumber}?", "Cancel purchase order")) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await _purchases.CancelAsync(p.PurchaseId);
            await ReloadAsync();
        }, "Purchase order cancelled.");
    }
}
