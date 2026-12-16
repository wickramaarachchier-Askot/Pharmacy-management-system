using System.Collections.ObjectModel;
using System.Windows.Input;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.DTOs;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.WPF.Helpers;

namespace MediCarePharmacy.WPF.ViewModels;

public sealed class UsersViewModel : PageViewModel
{
    private readonly IUserService _users;
    private readonly Debouncer _debouncer = new(TimeSpan.FromMilliseconds(300));
    private string _searchText = string.Empty;
    private User? _selected;
    private int _editId;
    private string _username = string.Empty;
    private string _fullName = string.Empty;
    private string? _email;
    private string? _phone;
    private int _roleId = 3;
    private bool _isActive = true;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;

    public UsersViewModel(ViewModelServices ui, IUserService users) : base(ui)
    {
        _users = users;
        NewCommand = new RelayCommand(StartNew);
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        ToggleActiveCommand = new AsyncRelayCommand(ToggleActiveAsync, () => Selected is not null);
        ResetPasswordCommand = new AsyncRelayCommand(ResetPasswordAsync, () => Selected is not null);
    }

    public override string Title => "User Management";
    public override string Subtitle => "Create accounts, assign roles, activate / deactivate users and reset passwords";

    public ObservableCollection<User> Users { get; } = new();
    public ObservableCollection<Role> Roles { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) _debouncer.Run(() => RunAsync(ReloadAsync)); }
    }

    public User? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value) || value is null) return;
            ClearAllErrors();
            _editId = value.UserId;
            Username = value.Username;
            FullName = value.FullName;
            Email = value.Email;
            Phone = value.Phone;
            RoleId = value.RoleId;
            IsActive = value.IsActive;
            Password = ConfirmPassword = string.Empty;
            RaiseFormState();
        }
    }

    public bool IsEditing => _editId != 0;
    public bool IsNew => !IsEditing;
    public string FormTitle => IsEditing ? $"Edit user - {Username}" : "Create user account";
    public string PasswordSectionTitle => IsEditing ? "Reset password" : "Initial password";
    public string ToggleActiveText => Selected?.IsActive == true ? "Deactivate" : "Activate";

    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string FullName { get => _fullName; set => SetProperty(ref _fullName, value); }
    public string? Email { get => _email; set => SetProperty(ref _email, value); }
    public string? Phone { get => _phone; set => SetProperty(ref _phone, value); }
    public int RoleId { get => _roleId; set => SetProperty(ref _roleId, value); }
    public bool IsActive { get => _isActive; set => SetProperty(ref _isActive, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }

    public ICommand NewCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ToggleActiveCommand { get; }
    public ICommand ResetPasswordCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        Roles.Clear();
        foreach (var r in await _users.GetRolesAsync()) Roles.Add(r);
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        var id = Selected?.UserId;
        Users.Clear();
        foreach (var u in await _users.GetAllAsync(SearchText)) Users.Add(u);
        _selected = id is null ? null : Users.FirstOrDefault(u => u.UserId == id);
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(ToggleActiveText));
    }

    private void StartNew()
    {
        _selected = null;
        OnPropertyChanged(nameof(Selected));
        _editId = 0;
        Username = FullName = string.Empty;
        Email = Phone = null;
        RoleId = 3;
        IsActive = true;
        Password = ConfirmPassword = string.Empty;
        RaiseFormState();
        ClearAllErrors();
    }

    private void RaiseFormState()
    {
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(IsNew));
        OnPropertyChanged(nameof(FormTitle));
        OnPropertyChanged(nameof(PasswordSectionTitle));
        OnPropertyChanged(nameof(ToggleActiveText));
    }

    private User BuildUser() => new()
    {
        UserId = _editId,
        Username = Username,
        FullName = FullName,
        Email = Email,
        Phone = Phone,
        RoleId = RoleId,
        IsActive = IsActive
    };

    private Task SaveAsync()
    {
        ClearAllErrors();
        var wasNew = IsNew;
        return RunAsync(async () =>
        {
            if (wasNew)
            {
                var created = await _users.CreateAsync(BuildUser(), Password, ConfirmPassword);
                _editId = created.UserId;
            }
            else
            {
                await _users.UpdateAsync(BuildUser());
            }
            Password = ConfirmPassword = string.Empty;
            var id = _editId;
            await ReloadAsync();
            Selected = Users.FirstOrDefault(u => u.UserId == id);
        }, wasNew ? "User account created." : "User updated.");
    }

    private Task ToggleActiveAsync()
    {
        if (Selected is not { } u) return Task.CompletedTask;
        var activate = !u.IsActive;
        if (!Ui.Dialogs.Confirm($"{(activate ? "Activate" : "Deactivate")} the account '{u.Username}'?", "User status")) return Task.CompletedTask;
        return RunAsync(async () =>
        {
            await _users.SetActiveAsync(u.UserId, activate);
            await ReloadAsync();
            Selected = Users.FirstOrDefault(x => x.UserId == u.UserId);
        }, activate ? "User activated." : "User deactivated.");
    }

    private Task ResetPasswordAsync()
    {
        if (Selected is not { } u) return Task.CompletedTask;
        ClearAllErrors();
        return RunAsync(async () =>
        {
            await _users.ResetPasswordAsync(u.UserId, Password, ConfirmPassword);
            Password = ConfirmPassword = string.Empty;
        }, $"Password reset for {u.Username}.");
    }
}

public sealed class SettingsViewModel : PageViewModel
{
    private readonly ISettingsService _settings;
    private PharmacySettings _model = new();

    public SettingsViewModel(ViewModelServices ui, ISettingsService settings) : base(ui)
    {
        _settings = settings;
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        ReloadCommand = new AsyncRelayCommand(LoadAsync);
    }

    public override string Title => "System Settings";
    public override string Subtitle => "Pharmacy details, receipt, currency, stock and expiry alert settings";

    public string PharmacyName { get => _model.PharmacyName; set { _model.PharmacyName = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(PharmacyName)); } }
    public string PharmacyAddress { get => _model.PharmacyAddress; set { _model.PharmacyAddress = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(PharmacyAddress)); } }
    public string PharmacyPhone { get => _model.PharmacyPhone; set { _model.PharmacyPhone = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(PharmacyPhone)); } }
    public string PharmacyEmail { get => _model.PharmacyEmail; set { _model.PharmacyEmail = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(PharmacyEmail)); } }
    public string PharmacyRegistrationNo { get => _model.PharmacyRegistrationNo; set { _model.PharmacyRegistrationNo = value; OnPropertyChanged(); } }
    public string ReceiptHeader { get => _model.ReceiptHeader; set { _model.ReceiptHeader = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(ReceiptHeader)); } }
    public string ReceiptFooter { get => _model.ReceiptFooter; set { _model.ReceiptFooter = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(ReceiptFooter)); } }
    public bool ReceiptShowCustomer { get => _model.ReceiptShowCustomer; set { _model.ReceiptShowCustomer = value; OnPropertyChanged(); } }
    public string CurrencyCode { get => _model.CurrencyCode; set { _model.CurrencyCode = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(CurrencyCode)); } }
    public string CurrencySymbol { get => _model.CurrencySymbol; set { _model.CurrencySymbol = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(CurrencySymbol)); } }
    public int ExpiryAlertDays { get => _model.ExpiryAlertDays; set { _model.ExpiryAlertDays = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(ExpiryAlertDays)); } }
    public int DefaultReorderLevel { get => _model.DefaultReorderLevel; set { _model.DefaultReorderLevel = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(DefaultReorderLevel)); } }
    public bool LowStockAlertEnabled { get => _model.LowStockAlertEnabled; set { _model.LowStockAlertEnabled = value; OnPropertyChanged(); } }
    public decimal MaxCashierDiscountPercent { get => _model.MaxCashierDiscountPercent; set { _model.MaxCashierDiscountPercent = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(MaxCashierDiscountPercent)); } }
    public decimal MaxPharmacistDiscountPercent { get => _model.MaxPharmacistDiscountPercent; set { _model.MaxPharmacistDiscountPercent = value; OnPropertyChanged(); OnPropertyValueChanged(nameof(MaxPharmacistDiscountPercent)); } }

    public ICommand SaveCommand { get; }
    public ICommand ReloadCommand { get; }

    protected override async Task LoadCoreAsync()
    {
        _model = await _settings.LoadAsync();
        ClearAllErrors();
        OnPropertyChanged(string.Empty); // refresh every bound field
    }

    private Task SaveAsync()
    {
        ClearAllErrors();
        return RunAsync(async () =>
        {
            await _settings.SaveAsync(_model.Clone());
            _model = _settings.Current.Clone();
            OnPropertyChanged(string.Empty);
        }, "Settings saved.");
    }
}
