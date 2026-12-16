using System.Collections.ObjectModel;
using System.Windows.Input;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.WPF.Helpers;

namespace MediCarePharmacy.WPF.ViewModels;

public sealed class CategoriesViewModel : PageViewModel
{
    private readonly ICategoryService _categories;
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(300));
    private string _searchText = string.Empty;
    private Category? _selected;
    private int _editId;
    private string _categoryName = string.Empty;
    private string? _description;

    public CategoriesViewModel(ViewModelServices ui, ICategoryService categories) : base(ui)
    {
        _categories = categories;
        NewCommand = new RelayCommand(StartNew);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => Selected is not null);
    }

    public override string Title => "Category Management";
    public override string Subtitle => "Organise medicines into categories";

    public ObservableCollection<Category> Categories { get; } = new();
    public ObservableCollection<Medicine> CategoryMedicines { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _debouncer.Run(() => RunAsync(ReloadAsync)); }
    }

    public Category? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value) || value is null) return;
            ClearAllErrors();
            _editId = value.CategoryId;
            CategoryName = value.CategoryName;
            Description = value.Description;
            RaiseFormState();
            _ = RunAsync(LoadMedicinesAsync);
        }
    }

    public bool IsEditing => _editId != 0;
    public string FormTitle => IsEditing ? "Edit category" : "Add new category";
    public string MedicinesTitle => Selected is null ? "Medicines in category" : $"Medicines in {Selected.CategoryName} ({CategoryMedicines.Count})";

    public string CategoryName { get => _categoryName; set => SetProperty(ref _categoryName, value); }
    public string? Description { get => _description; set => SetProperty(ref _description, value); }

    public ICommand NewCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }

    protected override Task LoadCoreAsync() => ReloadAsync();

    private async Task ReloadAsync()
    {
        var id = Selected?.CategoryId;
        Categories.Clear();
        foreach (var c in await _categories.GetAllAsync(SearchText)) Categories.Add(c);
        _selected = id is null ? null : Categories.FirstOrDefault(c => c.CategoryId == id);
        OnPropertyChanged(nameof(Selected));
    }

    private async Task LoadMedicinesAsync()
    {
        CategoryMedicines.Clear();
        if (Selected is null) return;
        foreach (var m in await _categories.GetMedicinesAsync(Selected.CategoryId)) CategoryMedicines.Add(m);
        OnPropertyChanged(nameof(MedicinesTitle));
    }

    private void StartNew()
    {
        _selected = null;
        OnPropertyChanged(nameof(Selected));
        _editId = 0;
        CategoryName = string.Empty;
        Description = null;
        CategoryMedicines.Clear();
        RaiseFormState();
        ClearAllErrors();
    }

    private void RaiseFormState()
    {
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(FormTitle));
        OnPropertyChanged(nameof(MedicinesTitle));
    }

    private Task SaveAsync()
    {
        ClearAllErrors();
        var wasNew = !IsEditing;
        return RunAsync(async () =>
        {
            var saved = await _categories.SaveAsync(new Category { CategoryId = _editId, CategoryName = CategoryName, Description = Description });
            _editId = saved.CategoryId;
            await ReloadAsync();
            _selected = Categories.FirstOrDefault(c => c.CategoryId == saved.CategoryId);
            OnPropertyChanged(nameof(Selected));
            await LoadMedicinesAsync();
            RaiseFormState();
        }, wasNew ? "Category added." : "Category updated.");
    }

    private Task DeleteAsync()
    {
        if (Selected is not { } c) return Task.CompletedTask;
        if (!Ui.Dialogs.Confirm($"Delete the category '{c.CategoryName}'?", "Delete category")) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await _categories.DeleteAsync(c.CategoryId);
            StartNew();
            await ReloadAsync();
        }, "Category deleted.");
    }
}

public sealed class SuppliersViewModel : PageViewModel
{
    private readonly ISupplierService _suppliers;
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(300));
    private string _searchText = string.Empty;
    private Supplier? _selected;
    private int _editId;
    private string _supplierCode = string.Empty;
    private string _supplierName = string.Empty;
    private string _companyName = string.Empty;
    private string _contactPerson = string.Empty;
    private string _phone = string.Empty;
    private string? _email;
    private string? _address;
    private bool _isActive = true;

    public SuppliersViewModel(ViewModelServices ui, ISupplierService suppliers) : base(ui)
    {
        _suppliers = suppliers;
        NewCommand = new AsyncRelayCommand(() => RunAsync(StartNewAsync));
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => Selected is not null);
    }

    public override string Title => "Supplier Management";
    public override string Subtitle => "Manage suppliers and view their purchase history";

    public ObservableCollection<Supplier> Suppliers { get; } = new();
    public ObservableCollection<Purchase> PurchaseHistory { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _debouncer.Run(() => RunAsync(ReloadAsync)); }
    }

    public Supplier? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value) || value is null) return;
            ClearAllErrors();
            _editId = value.SupplierId;
            SupplierCode = value.SupplierCode;
            SupplierName = value.SupplierName;
            CompanyName = value.CompanyName;
            ContactPerson = value.ContactPerson;
            Phone = value.Phone;
            Email = value.Email;
            Address = value.Address;
            IsActive = value.IsActive;
            RaiseFormState();
            _ = RunAsync(LoadHistoryAsync);
        }
    }

    public bool IsEditing => _editId != 0;
    public string FormTitle => IsEditing ? "Edit supplier" : "Add new supplier";
    public string HistoryTitle => Selected is null ? "Purchase history" : $"Purchase history - {Selected.CompanyName}";
    public decimal HistoryTotal => PurchaseHistory.Where(p => p.Status == "Received").Sum(p => p.TotalAmount);

    public string SupplierCode { get => _supplierCode; private set => SetProperty(ref _supplierCode, value); }
    public string SupplierName { get => _supplierName; set => SetProperty(ref _supplierName, value); }
    public string CompanyName { get => _companyName; set => SetProperty(ref _companyName, value); }
    public string ContactPerson { get => _contactPerson; set => SetProperty(ref _contactPerson, value); }
    public string Phone { get => _phone; set => SetProperty(ref _phone, value); }
    public string? Email { get => _email; set => SetProperty(ref _email, value); }
    public string? Address { get => _address; set => SetProperty(ref _address, value); }
    public bool IsActive { get => _isActive; set => SetProperty(ref _isActive, value); }

    public ICommand NewCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        await ReloadAsync();
        if (!IsEditing) await StartNewAsync();
    }

    private async Task ReloadAsync()
    {
        var id = Selected?.SupplierId;
        Suppliers.Clear();
        foreach (var s in await _suppliers.GetAllAsync(SearchText)) Suppliers.Add(s);
        _selected = id is null ? null : Suppliers.FirstOrDefault(s => s.SupplierId == id);
        OnPropertyChanged(nameof(Selected));
    }

    private async Task LoadHistoryAsync()
    {
        PurchaseHistory.Clear();
        if (Selected is not null)
            foreach (var p in await _suppliers.GetPurchaseHistoryAsync(Selected.SupplierId)) PurchaseHistory.Add(p);
        OnPropertyChanged(nameof(HistoryTitle));
        OnPropertyChanged(nameof(HistoryTotal));
    }

    private async Task StartNewAsync()
    {
        _selected = null;
        OnPropertyChanged(nameof(Selected));
        _editId = 0;
        SupplierCode = await _suppliers.GetNextCodeAsync();
        SupplierName = CompanyName = ContactPerson = Phone = string.Empty;
        Email = Address = null;
        IsActive = true;
        PurchaseHistory.Clear();
        RaiseFormState();
        ClearAllErrors();
    }

    private void RaiseFormState()
    {
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(FormTitle));
        OnPropertyChanged(nameof(HistoryTitle));
        OnPropertyChanged(nameof(HistoryTotal));
    }

    private Task SaveAsync()
    {
        ClearAllErrors();
        var wasNew = !IsEditing;
        return RunAsync(async () =>
        {
            var saved = await _suppliers.SaveAsync(new Supplier
            {
                SupplierId = _editId,
                SupplierCode = SupplierCode,
                SupplierName = SupplierName,
                CompanyName = CompanyName,
                ContactPerson = ContactPerson,
                Phone = Phone,
                Email = Email,
                Address = Address,
                IsActive = IsActive
            });
            _editId = saved.SupplierId;
            await ReloadAsync();
            Selected = Suppliers.FirstOrDefault(s => s.SupplierId == saved.SupplierId);
        }, wasNew ? "Supplier added." : "Supplier updated.");
    }

    private Task DeleteAsync()
    {
        if (Selected is not { } s) return Task.CompletedTask;
        if (!Ui.Dialogs.Confirm($"Delete supplier '{s.CompanyName}'?", "Delete supplier")) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await _suppliers.DeleteAsync(s.SupplierId);
            await ReloadAsync();
            await StartNewAsync();
        }, "Supplier deleted.");
    }
}

public sealed class CustomersViewModel : PageViewModel
{
    private readonly ICustomerService _customers;
    private readonly ISalesService _sales;
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(300));
    private string _searchText = string.Empty;
    private Customer? _selected;
    private Sale? _selectedSale;
    private int _editId;
    private string _customerCode = string.Empty;
    private string _customerName = string.Empty;
    private string _phone = string.Empty;
    private string? _email;
    private string? _address;

    public CustomersViewModel(ViewModelServices ui, ICustomerService customers, ISalesService sales) : base(ui)
    {
        _customers = customers;
        _sales = sales;
        NewCommand = new AsyncRelayCommand(() => RunAsync(StartNewAsync));
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        ViewReceiptCommand = new AsyncRelayCommand(ViewReceiptAsync, () => SelectedSale is not null);
    }

    public override string Title => "Customer Management";
    public override string Subtitle => "Register customers and review their purchase history (walk-in customers need no registration)";

    public ObservableCollection<Customer> Customers { get; } = new();
    public ObservableCollection<Sale> PurchaseHistory { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _debouncer.Run(() => RunAsync(ReloadAsync)); }
    }

    public Customer? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value) || value is null) return;
            ClearAllErrors();
            _editId = value.CustomerId;
            CustomerCode = value.CustomerCode;
            CustomerName = value.CustomerName;
            Phone = value.Phone;
            Email = value.Email;
            Address = value.Address;
            RaiseFormState();
            _ = RunAsync(LoadHistoryAsync);
        }
    }

    public Sale? SelectedSale { get => _selectedSale; set => SetProperty(ref _selectedSale, value); }

    public bool IsEditing => _editId != 0;
    public bool HasSelection => Selected is not null;
    public string FormTitle => IsEditing ? "Edit customer" : "Register new customer";
    public string HistoryTitle => Selected is null ? "Purchase history" : $"Purchase history - {Selected.CustomerName}";

    public string CustomerCode { get => _customerCode; private set => SetProperty(ref _customerCode, value); }
    public string CustomerName { get => _customerName; set => SetProperty(ref _customerName, value); }
    public string Phone { get => _phone; set => SetProperty(ref _phone, value); }
    public string? Email { get => _email; set => SetProperty(ref _email, value); }
    public string? Address { get => _address; set => SetProperty(ref _address, value); }

    public ICommand NewCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ViewReceiptCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        await ReloadAsync();
        if (!IsEditing) await StartNewAsync();
    }

    private async Task ReloadAsync()
    {
        var id = Selected?.CustomerId;
        Customers.Clear();
        foreach (var c in await _customers.GetAllAsync(SearchText)) Customers.Add(c);
        _selected = id is null ? null : Customers.FirstOrDefault(c => c.CustomerId == id);
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(HasSelection));
    }

    private async Task LoadHistoryAsync()
    {
        PurchaseHistory.Clear();
        if (Selected is not null)
            foreach (var s in await _customers.GetPurchaseHistoryAsync(Selected.CustomerId)) PurchaseHistory.Add(s);
        OnPropertyChanged(nameof(HistoryTitle));
    }

    private async Task StartNewAsync()
    {
        _selected = null;
        OnPropertyChanged(nameof(Selected));
        _editId = 0;
        CustomerCode = await _customers.GetNextCodeAsync();
        CustomerName = Phone = string.Empty;
        Email = Address = null;
        PurchaseHistory.Clear();
        RaiseFormState();
        ClearAllErrors();
    }

    private void RaiseFormState()
    {
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(FormTitle));
        OnPropertyChanged(nameof(HistoryTitle));
    }

    private Task SaveAsync()
    {
        ClearAllErrors();
        var wasNew = !IsEditing;
        return RunAsync(async () =>
        {
            var saved = await _customers.SaveAsync(new Customer
            {
                CustomerId = _editId,
                CustomerCode = CustomerCode,
                CustomerName = CustomerName,
                Phone = Phone,
                Email = Email,
                Address = Address
            });
            _editId = saved.CustomerId;
            await ReloadAsync();
            Selected = Customers.FirstOrDefault(c => c.CustomerId == saved.CustomerId);
        }, wasNew ? "Customer registered." : "Customer updated.");
    }

    private Task ViewReceiptAsync() => RunAsync(async () =>
    {
        if (SelectedSale is null) return;
        var sale = await _sales.GetSaleAsync(SelectedSale.SaleId);
        if (sale is not null) Ui.Dialogs.ShowReceipt(sale);
    });
}
