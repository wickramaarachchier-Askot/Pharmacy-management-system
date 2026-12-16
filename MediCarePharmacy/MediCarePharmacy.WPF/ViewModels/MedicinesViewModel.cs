using System.Collections.ObjectModel;
using System.Windows.Input;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.WPF.Helpers;

namespace MediCarePharmacy.WPF.ViewModels;

public sealed class MedicinesViewModel : PageViewModel
{
    private const string AllManufacturers = "All manufacturers";

    private readonly IMedicineService _medicines;
    private readonly ICategoryService _categories;
    private readonly ISettingsService _settings;
    private readonly Debouncer _searchDebouncer = new(TimeSpan.FromMilliseconds(350));

    private string _searchText = string.Empty;
    private int _filterCategoryId;
    private string _filterManufacturer = AllManufacturers;
    private string _filterStatus = "All";
    private Medicine? _selectedMedicine;

    private int _editId;
    private string _medicineCode = string.Empty;
    private string _medicineName = string.Empty;
    private string _genericName = string.Empty;
    private int _categoryId;
    private string _manufacturer = string.Empty;
    private string? _description;
    private decimal _purchasePrice;
    private decimal _sellingPrice;
    private int _reorderLevel;
    private string _status = "Active";

    public MedicinesViewModel(ViewModelServices ui, IMedicineService medicines, ICategoryService categories, ISettingsService settings) : base(ui)
    {
        _medicines = medicines;
        _categories = categories;
        _settings = settings;

        NewCommand = new AsyncRelayCommand(() => RunAsync(StartNewAsync));
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => SelectedMedicine is not null);
        ClearFiltersCommand = new AsyncRelayCommand(ClearFiltersAsync);
        SearchCommand = new AsyncRelayCommand(() => RunAsync(ReloadAsync));
    }

    public override string Title => "Medicine Management";
    public override string Subtitle => "Add, update, search and filter the medicine catalogue";

    public ObservableCollection<Medicine> Medicines { get; } = new();
    public ObservableCollection<Category> Categories { get; } = new();
    public ObservableCollection<Category> FilterCategories { get; } = new();
    public ObservableCollection<string> Manufacturers { get; } = new();
    public IReadOnlyList<string> StatusFilters { get; } = new[] { "All", "Active", "Inactive" };
    public IReadOnlyList<string> Statuses { get; } = new[] { "Active", "Inactive" };

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _searchDebouncer.Run(() => RunAsync(ReloadAsync)); }
    }

    public int FilterCategoryId
    {
        get => _filterCategoryId;
        set { if (SetProperty(ref _filterCategoryId, value)) _ = RunAsync(ReloadAsync); }
    }

    public string FilterManufacturer
    {
        get => _filterManufacturer;
        set { if (SetProperty(ref _filterManufacturer, value ?? AllManufacturers)) _ = RunAsync(ReloadAsync); }
    }

    public string FilterStatus
    {
        get => _filterStatus;
        set { if (SetProperty(ref _filterStatus, value ?? "All")) _ = RunAsync(ReloadAsync); }
    }

    public Medicine? SelectedMedicine
    {
        get => _selectedMedicine;
        set
        {
            if (SetProperty(ref _selectedMedicine, value) && value is not null) LoadIntoForm(value);
            OnPropertyChanged(nameof(HasSelection));
        }
    }

    public bool HasSelection => SelectedMedicine is not null;
    public bool IsEditing => _editId != 0;
    public string FormTitle => IsEditing ? "Edit medicine" : "Add new medicine";
    public int ResultCount => Medicines.Count;

    public string MedicineCode { get => _medicineCode; set => SetProperty(ref _medicineCode, value); }
    public string MedicineName { get => _medicineName; set => SetProperty(ref _medicineName, value); }
    public string GenericName { get => _genericName; set => SetProperty(ref _genericName, value); }
    public int CategoryId { get => _categoryId; set => SetProperty(ref _categoryId, value); }
    public string Manufacturer { get => _manufacturer; set => SetProperty(ref _manufacturer, value); }
    public string? Description { get => _description; set => SetProperty(ref _description, value); }
    public decimal PurchasePrice { get => _purchasePrice; set => SetProperty(ref _purchasePrice, value); }
    public decimal SellingPrice { get => _sellingPrice; set => SetProperty(ref _sellingPrice, value); }
    public int ReorderLevel { get => _reorderLevel; set => SetProperty(ref _reorderLevel, value); }
    public string Status { get => _status; set => SetProperty(ref _status, value); }

    public ICommand NewCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand SearchCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        var categories = await _categories.GetAllAsync();
        Categories.Clear();
        FilterCategories.Clear();
        FilterCategories.Add(new Category { CategoryId = 0, CategoryName = "All categories" });
        foreach (var c in categories)
        {
            Categories.Add(c);
            FilterCategories.Add(c);
        }

        Manufacturers.Clear();
        Manufacturers.Add(AllManufacturers);
        foreach (var m in await _medicines.GetManufacturersAsync()) Manufacturers.Add(m);

        await ReloadAsync();
        if (!IsEditing) await StartNewAsync();
    }

    private async Task ReloadAsync()
    {
        var selectedId = SelectedMedicine?.MedicineId;
        var list = await _medicines.GetAllAsync(new MedicineFilter
        {
            Search = SearchText,
            CategoryId = FilterCategoryId == 0 ? null : FilterCategoryId,
            Manufacturer = FilterManufacturer == AllManufacturers ? null : FilterManufacturer,
            Status = FilterStatus == "All" ? null : FilterStatus
        });
        Medicines.Clear();
        foreach (var m in list) Medicines.Add(m);
        OnPropertyChanged(nameof(ResultCount));
        if (selectedId is not null)
        {
            _selectedMedicine = Medicines.FirstOrDefault(m => m.MedicineId == selectedId);
            OnPropertyChanged(nameof(SelectedMedicine));
            OnPropertyChanged(nameof(HasSelection));
        }
    }

    private async Task StartNewAsync()
    {
        ClearAllErrors();
        _selectedMedicine = null;
        OnPropertyChanged(nameof(SelectedMedicine));
        OnPropertyChanged(nameof(HasSelection));
        _editId = 0;
        MedicineCode = await _medicines.GetNextCodeAsync();
        MedicineName = GenericName = Manufacturer = string.Empty;
        Description = null;
        CategoryId = 0;
        PurchasePrice = SellingPrice = 0;
        ReorderLevel = _settings.Current.DefaultReorderLevel;
        Status = "Active";
        RaiseFormState();
        ClearAllErrors();
    }

    private void LoadIntoForm(Medicine m)
    {
        ClearAllErrors();
        _editId = m.MedicineId;
        MedicineCode = m.MedicineCode;
        MedicineName = m.MedicineName;
        GenericName = m.GenericName;
        CategoryId = m.CategoryId;
        Manufacturer = m.Manufacturer;
        Description = m.Description;
        PurchasePrice = m.PurchasePrice;
        SellingPrice = m.SellingPrice;
        ReorderLevel = m.ReorderLevel;
        Status = m.Status;
        RaiseFormState();
    }

    private void RaiseFormState()
    {
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(FormTitle));
    }

    private Task SaveAsync()
    {
        ClearAllErrors();
        var wasNew = !IsEditing;
        return RunAsync(async () =>
        {
            var saved = await _medicines.SaveAsync(new Medicine
            {
                MedicineId = _editId,
                MedicineCode = MedicineCode,
                MedicineName = MedicineName,
                GenericName = GenericName,
                CategoryId = CategoryId,
                Manufacturer = Manufacturer,
                Description = Description,
                PurchasePrice = PurchasePrice,
                SellingPrice = SellingPrice,
                ReorderLevel = ReorderLevel,
                Status = Status
            });
            _editId = saved.MedicineId;
            if (!Manufacturers.Contains(saved.Manufacturer)) Manufacturers.Add(saved.Manufacturer);
            await ReloadAsync();
            SelectedMedicine = Medicines.FirstOrDefault(x => x.MedicineId == saved.MedicineId);
            RaiseFormState();
        }, wasNew ? "Medicine added successfully." : "Medicine updated successfully.");
    }

    private Task DeleteAsync()
    {
        if (SelectedMedicine is not { } m) return Task.CompletedTask;
        if (!Ui.Dialogs.Confirm($"Delete {m.MedicineName} ({m.MedicineCode})?\nThis cannot be undone.", "Delete medicine")) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await _medicines.DeleteAsync(m.MedicineId);
            await ReloadAsync();
            await StartNewAsync();
        }, "Medicine deleted.");
    }

    private async Task ClearFiltersAsync()
    {
        _searchText = string.Empty;
        _filterCategoryId = 0;
        _filterManufacturer = AllManufacturers;
        _filterStatus = "All";
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(FilterCategoryId));
        OnPropertyChanged(nameof(FilterManufacturer));
        OnPropertyChanged(nameof(FilterStatus));
        await RunAsync(ReloadAsync);
    }
}
