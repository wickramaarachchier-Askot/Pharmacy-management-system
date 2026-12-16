using System.Collections.ObjectModel;
using System.Windows.Input;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.Models.Exceptions;
using MediCarePharmacy.WPF.Helpers;

namespace MediCarePharmacy.WPF.ViewModels;

/// <summary>A line in the POS cart (one batch of one medicine).</summary>
public sealed class CartItemViewModel : ObservableObject
{
    private int _quantity;

    public int MedicineId { get; init; }
    public string MedicineName { get; init; } = string.Empty;
    public int BatchId { get; init; }
    public string BatchNumber { get; init; } = string.Empty;
    public DateTime ExpiryDate { get; init; }
    public decimal UnitPrice { get; init; }
    public int MaxQuantity { get; init; }

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (SetProperty(ref _quantity, value)) OnPropertyChanged(nameof(LineTotal));
        }
    }

    public decimal LineTotal => Math.Round(UnitPrice * Quantity, 2, MidpointRounding.AwayFromZero);
}

/// <summary>Batch choice for the selected medicine. BatchId 0 = automatic FEFO allocation.</summary>
public sealed record BatchOption(int BatchId, string Label, MedicineBatch? Batch);

public sealed class PosViewModel : PageViewModel
{
    private readonly ISalesService _sales;
    private readonly Debouncer _searchDebouncer = new(TimeSpan.FromMilliseconds(300));

    private string _searchText = string.Empty;
    private Medicine? _selectedMedicine;
    private int _selectedBatchId;
    private int _addQuantity = 1;

    private string _customerSearch = string.Empty;
    private Customer? _selectedCustomer;

    private decimal _discountPercent;
    private string? _discountError;
    private PaymentMethod _paymentMethod = PaymentMethod.Cash;
    private decimal _amountTendered;
    private string? _referenceNumber;
    private SaleTotals _totals;

    public PosViewModel(ViewModelServices ui, ISalesService sales) : base(ui)
    {
        _sales = sales;
        SearchCommand = new AsyncRelayCommand(() => RunAsync(SearchMedicinesAsync));
        AddToCartCommand = new AsyncRelayCommand(() => RunAsync(AddToCartAsync), () => SelectedMedicine is not null);
        IncreaseCommand = new RelayCommand(p => ChangeQuantity(p as CartItemViewModel, +1));
        DecreaseCommand = new RelayCommand(p => ChangeQuantity(p as CartItemViewModel, -1));
        RemoveItemCommand = new RelayCommand(p => { if (p is CartItemViewModel item) { Cart.Remove(item); Recalculate(); } });
        ClearCartCommand = new RelayCommand(ClearCart, () => Cart.Count > 0);
        SearchCustomerCommand = new AsyncRelayCommand(() => RunAsync(SearchCustomersAsync));
        ClearCustomerCommand = new RelayCommand(() => SelectedCustomer = null);
        ExactAmountCommand = new RelayCommand(() => AmountTendered = Total);
        CompleteSaleCommand = new AsyncRelayCommand(CompleteSaleAsync, () => Cart.Count > 0);
        Cart.CollectionChanged += (_, _) => Recalculate();
    }

    public override string Title => "Point of Sale";
    public override string Subtitle => "Search medicines, build the cart and complete the sale (F9)";

    public ObservableCollection<Medicine> SearchResults { get; } = new();
    public ObservableCollection<BatchOption> BatchOptions { get; } = new();
    public ObservableCollection<CartItemViewModel> Cart { get; } = new();
    public ObservableCollection<Customer> CustomerResults { get; } = new();
    public IReadOnlyList<Option<PaymentMethod>> PaymentMethods { get; } = new[]
    {
        new Option<PaymentMethod>(PaymentMethod.Cash, "Cash"),
        new Option<PaymentMethod>(PaymentMethod.Card, "Card"),
        new Option<PaymentMethod>(PaymentMethod.BankTransfer, "Bank transfer"),
        new Option<PaymentMethod>(PaymentMethod.MobileWallet, "Mobile wallet (e.g. eZ Cash / FriMi)")
    };

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _searchDebouncer.Run(() => RunAsync(SearchMedicinesAsync)); }
    }

    public Medicine? SelectedMedicine
    {
        get => _selectedMedicine;
        set
        {
            if (!SetProperty(ref _selectedMedicine, value)) return;
            OnPropertyChanged(nameof(HasSelectedMedicine));
            _ = RunAsync(LoadBatchesAsync);
        }
    }

    public bool HasSelectedMedicine => SelectedMedicine is not null;
    public int SelectedBatchId { get => _selectedBatchId; set => SetProperty(ref _selectedBatchId, value); }
    public int AddQuantity { get => _addQuantity; set => SetProperty(ref _addQuantity, value); }

    public string CustomerSearch { get => _customerSearch; set => SetProperty(ref _customerSearch, value); }

    public Customer? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            if (SetProperty(ref _selectedCustomer, value)) OnPropertyChanged(nameof(CustomerDisplay));
        }
    }

    public string CustomerDisplay => SelectedCustomer?.DisplayName ?? "Walk-in customer";

    public decimal MaxDiscount => _sales.GetMaxDiscountPercent();
    public string DiscountHint => $"Discount % (max {MaxDiscount:0.##}%)";

    public decimal DiscountPercent
    {
        get => _discountPercent;
        set { if (SetProperty(ref _discountPercent, value)) Recalculate(); }
    }

    public string? DiscountError { get => _discountError; private set => SetProperty(ref _discountError, value); }

    public PaymentMethod PaymentMethod
    {
        get => _paymentMethod;
        set
        {
            if (!SetProperty(ref _paymentMethod, value)) return;
            OnPropertyChanged(nameof(IsCash));
            OnPropertyChanged(nameof(IsNonCash));
            OnPropertyChanged(nameof(Change));
        }
    }

    public bool IsCash => PaymentMethod == PaymentMethod.Cash;
    public bool IsNonCash => !IsCash;

    public decimal AmountTendered
    {
        get => _amountTendered;
        set { if (SetProperty(ref _amountTendered, value)) OnPropertyChanged(nameof(Change)); }
    }

    public string? ReferenceNumber { get => _referenceNumber; set => SetProperty(ref _referenceNumber, value); }

    public decimal SubTotal => _totals.SubTotal;
    public decimal DiscountAmount => _totals.DiscountAmount;
    public decimal Total => _totals.Total;
    public decimal Change => IsCash && AmountTendered >= Total ? AmountTendered - Total : 0m;
    public int CartUnits => Cart.Sum(c => c.Quantity);

    public ICommand SearchCommand { get; }
    public ICommand AddToCartCommand { get; }
    public ICommand IncreaseCommand { get; }
    public ICommand DecreaseCommand { get; }
    public ICommand RemoveItemCommand { get; }
    public ICommand ClearCartCommand { get; }
    public ICommand SearchCustomerCommand { get; }
    public ICommand ClearCustomerCommand { get; }
    public ICommand ExactAmountCommand { get; }
    public ICommand CompleteSaleCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        OnPropertyChanged(nameof(MaxDiscount));
        OnPropertyChanged(nameof(DiscountHint));
        await SearchMedicinesAsync();
        await SearchCustomersAsync();
    }

    private async Task SearchMedicinesAsync()
    {
        var selectedId = SelectedMedicine?.MedicineId;
        SearchResults.Clear();
        foreach (var m in await _sales.SearchMedicinesAsync(SearchText)) SearchResults.Add(m);
        _selectedMedicine = selectedId is null ? null : SearchResults.FirstOrDefault(m => m.MedicineId == selectedId);
        OnPropertyChanged(nameof(SelectedMedicine));
        OnPropertyChanged(nameof(HasSelectedMedicine));
        if (_selectedMedicine is null) BatchOptions.Clear();
    }

    private async Task LoadBatchesAsync()
    {
        BatchOptions.Clear();
        if (SelectedMedicine is null) return;
        BatchOptions.Add(new BatchOption(0, "Automatic - earliest expiry first (FEFO)", null));
        foreach (var b in await _sales.GetSellableBatchesAsync(SelectedMedicine.MedicineId))
            BatchOptions.Add(new BatchOption(b.BatchId, $"{b.BatchNumber}  •  exp {b.ExpiryDate:yyyy-MM-dd}  •  {b.AvailableQuantity} left  •  {b.SellingPrice:N2}", b));
        SelectedBatchId = 0;
        AddQuantity = 1;
    }

    private async Task AddToCartAsync()
    {
        if (SelectedMedicine is not { } medicine)
            throw new BusinessRuleException("Select a medicine first.");
        if (AddQuantity <= 0)
            throw new BusinessRuleException("Quantity must be a positive whole number.");

        var reserved = Cart.GroupBy(c => c.BatchId).ToDictionary(g => g.Key, g => g.Sum(c => c.Quantity));
        List<BatchAllocation> allocations;

        if (SelectedBatchId == 0)
        {
            allocations = await _sales.AllocateAsync(medicine.MedicineId, AddQuantity, reserved);
        }
        else
        {
            var batch = BatchOptions.FirstOrDefault(o => o.BatchId == SelectedBatchId)?.Batch
                        ?? throw new BusinessRuleException("The selected batch is no longer available.");
            if (batch.IsExpired)
                throw new BusinessRuleException($"Batch {batch.BatchNumber} has expired and cannot be sold.");
            var free = batch.AvailableQuantity - reserved.GetValueOrDefault(batch.BatchId);
            if (AddQuantity > free)
                throw new BusinessRuleException($"Insufficient stock in batch {batch.BatchNumber}: {Math.Max(free, 0)} unit(s) available.");
            allocations = new List<BatchAllocation>
            {
                new()
                {
                    BatchId = batch.BatchId, MedicineId = batch.MedicineId, MedicineName = batch.MedicineName,
                    BatchNumber = batch.BatchNumber, ExpiryDate = batch.ExpiryDate, Quantity = AddQuantity,
                    AvailableQuantity = batch.AvailableQuantity, UnitPrice = batch.SellingPrice
                }
            };
        }

        foreach (var a in allocations)
        {
            var existing = Cart.FirstOrDefault(c => c.BatchId == a.BatchId);
            if (existing is not null)
            {
                existing.Quantity += a.Quantity;
            }
            else
            {
                Cart.Add(new CartItemViewModel
                {
                    MedicineId = a.MedicineId,
                    MedicineName = medicine.MedicineName,
                    BatchId = a.BatchId,
                    BatchNumber = a.BatchNumber,
                    ExpiryDate = a.ExpiryDate,
                    UnitPrice = a.UnitPrice,
                    MaxQuantity = a.AvailableQuantity,
                    Quantity = a.Quantity
                });
            }
        }

        AddQuantity = 1;
        Recalculate();
    }

    private void ChangeQuantity(CartItemViewModel? item, int delta)
    {
        if (item is null) return;
        var next = item.Quantity + delta;
        if (next <= 0)
        {
            Cart.Remove(item);
        }
        else if (next > item.MaxQuantity)
        {
            Ui.Dialogs.ShowWarning($"Only {item.MaxQuantity} unit(s) are available in batch {item.BatchNumber}.");
            return;
        }
        else
        {
            item.Quantity = next;
        }
        Recalculate();
    }

    private void ClearCart()
    {
        if (Cart.Count > 0 && !Ui.Dialogs.Confirm("Remove all items from the cart?", "Clear cart")) return;
        ResetSale();
    }

    private void ResetSale()
    {
        Cart.Clear();
        DiscountPercent = 0;
        AmountTendered = 0;
        ReferenceNumber = null;
        PaymentMethod = PaymentMethod.Cash;
        SelectedCustomer = null;
        CustomerSearch = string.Empty;
        Recalculate();
    }

    private async Task SearchCustomersAsync()
    {
        CustomerResults.Clear();
        foreach (var c in (await _sales.SearchCustomersAsync(CustomerSearch)).Take(30)) CustomerResults.Add(c);
        if (CustomerResults.Count == 1 && !string.IsNullOrWhiteSpace(CustomerSearch)) SelectedCustomer = CustomerResults[0];
    }

    private void Recalculate()
    {
        var max = MaxDiscount;
        decimal discount = DiscountPercent;
        if (DiscountPercent < 0 || DiscountPercent > max)
        {
            DiscountError = $"Discount must be between 0 and {max:0.##}% for your role.";
            discount = 0;
        }
        else
        {
            DiscountError = null;
        }

        _totals = _sales.CalculateTotals(
            Cart.Select(c => new SaleLineRequest { MedicineId = c.MedicineId, MedicineName = c.MedicineName, BatchId = c.BatchId, Quantity = c.Quantity, UnitPrice = c.UnitPrice }),
            discount);

        OnPropertyChanged(nameof(SubTotal));
        OnPropertyChanged(nameof(DiscountAmount));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(Change));
        OnPropertyChanged(nameof(CartUnits));
        CommandManager.InvalidateRequerySuggested();
    }

    private async Task CompleteSaleAsync()
    {
        if (DiscountError is not null)
        {
            Ui.Dialogs.ShowWarning(DiscountError);
            return;
        }

        Sale? completed = null;
        var ok = await RunAsync(async () =>
        {
            completed = await _sales.CompleteSaleAsync(new SaleRequest
            {
                CustomerId = SelectedCustomer?.CustomerId,
                DiscountPercent = DiscountPercent,
                PaymentMethod = PaymentMethod,
                AmountTendered = IsCash ? AmountTendered : Total,
                ReferenceNumber = ReferenceNumber,
                Lines = Cart.Select(c => new SaleLineRequest
                {
                    MedicineId = c.MedicineId,
                    MedicineName = c.MedicineName,
                    BatchId = c.BatchId,
                    Quantity = c.Quantity,
                    UnitPrice = c.UnitPrice
                }).ToList()
            });

            ResetSale();
            _selectedMedicine = null;
            OnPropertyChanged(nameof(SelectedMedicine));
            OnPropertyChanged(nameof(HasSelectedMedicine));
            BatchOptions.Clear();
            await SearchMedicinesAsync();
        });

        if (ok && completed is not null)
        {
            Ui.Notifications.Success($"Sale {completed.InvoiceNumber} completed.");
            Ui.Dialogs.ShowReceipt(completed);
        }
    }
}
