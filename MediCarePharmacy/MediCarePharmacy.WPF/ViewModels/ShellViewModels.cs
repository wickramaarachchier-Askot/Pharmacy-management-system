using System.Collections.ObjectModel;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Data.Database;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.Models.Enums;
using MediCarePharmacy.WPF.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.WPF.ViewModels;

public sealed class LoginViewModel : ViewModelBase
{
    private readonly IAuthService _auth;
    private readonly ISettingsService _settings;
    private readonly IAppNavigator _navigator;
    private readonly IDbConnectionFactory _db;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private string? _errorMessage;
    private bool _isDatabaseOnline = true;

    public LoginViewModel(ViewModelServices ui, IAuthService auth, ISettingsService settings, IAppNavigator navigator, IDbConnectionFactory db)
        : base(ui)
    {
        _auth = auth;
        _settings = settings;
        _navigator = navigator;
        _db = db;
        LoginCommand = new AsyncRelayCommand(LoginAsync, () => !IsBusy);
        ExitCommand = new RelayCommand(() => System.Windows.Application.Current.Shutdown());
    }

    public string Username { get => _username; set { if (SetProperty(ref _username, value)) ErrorMessage = null; } }
    public string Password { get => _password; set { if (SetProperty(ref _password, value)) ErrorMessage = null; } }
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
    public bool IsDatabaseOnline { get => _isDatabaseOnline; private set => SetProperty(ref _isDatabaseOnline, value); }

    public ICommand LoginCommand { get; }
    public ICommand ExitCommand { get; }

    public async Task CheckDatabaseAsync() => IsDatabaseOnline = await _db.CanConnectAsync();

    private async Task LoginAsync()
    {
        ErrorMessage = null;
        await RunAsync(async () =>
        {
            if (!await _db.CanConnectAsync())
            {
                IsDatabaseOnline = false;
                ErrorMessage = "Cannot connect to the database. Make sure SQL Server is running and the connection string in appsettings.json is correct.";
                return;
            }
            IsDatabaseOnline = true;

            var result = await _auth.LoginAsync(Username, Password);
            if (!result.Success)
            {
                ErrorMessage = result.Message;
                Password = string.Empty;
                return;
            }

            await _settings.LoadAsync();
            Password = string.Empty;
            _navigator.ShowMain();
        });
    }
}

public sealed class NavItem : ObservableObject
{
    private bool _isSelected;

    public NavItem(string title, PackIconKind icon, Type viewModelType)
    {
        Title = title;
        Icon = icon;
        ViewModelType = viewModelType;
    }

    public string Title { get; }
    public PackIconKind Icon { get; }
    public Type ViewModelType { get; }
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
}

public sealed class MainViewModel : ViewModelBase
{
    private readonly IServiceProvider _services;
    private readonly IAuthService _auth;
    private readonly IAppNavigator _navigator;
    private object? _currentPage;
    private string _pageTitle = string.Empty;
    private string _pageSubtitle = string.Empty;

    public MainViewModel(ViewModelServices ui, IServiceProvider services, IAuthService auth, IAppNavigator navigator, ISettingsService settings)
        : base(ui)
    {
        _services = services;
        _auth = auth;
        _navigator = navigator;

        var user = ui.Session.CurrentUser;
        UserFullName = user?.FullName ?? string.Empty;
        UserRoleName = user?.RoleName ?? string.Empty;
        UserInitials = string.Concat((user?.FullName ?? "?").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
        PharmacyName = settings.Current.PharmacyName;

        // Only items the signed-in role may use are shown (permissions are enforced again in the business layer).
        void Add(string title, PackIconKind icon, Type vm, params Permission[] permissions)
        {
            if (permissions.Any(Can)) NavItems.Add(new NavItem(title, icon, vm));
        }
        Add("Dashboard", PackIconKind.ViewDashboard, typeof(DashboardViewModel), Permission.ViewDashboard);
        Add("Point of Sale", PackIconKind.CashRegister, typeof(PosViewModel), Permission.ProcessSales);
        Add("Medicines", PackIconKind.Pill, typeof(MedicinesViewModel), Permission.ManageMedicines);
        Add("Inventory & Batches", PackIconKind.PackageVariantClosed, typeof(BatchesViewModel), Permission.ManageInventory);
        Add("Categories", PackIconKind.Shape, typeof(CategoriesViewModel), Permission.ManageCategories);
        Add("Suppliers", PackIconKind.TruckDelivery, typeof(SuppliersViewModel), Permission.ManageSuppliers);
        Add("Purchases", PackIconKind.ClipboardList, typeof(PurchasesViewModel), Permission.ManagePurchases);
        Add("Customers", PackIconKind.AccountGroup, typeof(CustomersViewModel), Permission.ManageCustomers);
        Add("Reports", PackIconKind.FileChart, typeof(ReportsViewModel), Permission.ViewSalesReports, Permission.ViewInventoryReports, Permission.ViewAuditLogs);
        Add("Users", PackIconKind.AccountCog, typeof(UsersViewModel), Permission.ManageUsers);
        Add("Settings", PackIconKind.Cog, typeof(SettingsViewModel), Permission.ManageSettings);

        NavigateCommand = new AsyncRelayCommand(p => p is NavItem item ? NavigateAsync(item) : Task.CompletedTask);
        RefreshCommand = new AsyncRelayCommand(() => CurrentPage is IPageViewModel page ? page.LoadAsync() : Task.CompletedTask);
        LogoutCommand = new AsyncRelayCommand(LogoutAsync);
        ChangePasswordCommand = new RelayCommand(() => Ui.Dialogs.ShowChangePassword());
    }

    public ObservableCollection<NavItem> NavItems { get; } = new();
    public string UserFullName { get; }
    public string UserRoleName { get; }
    public string UserInitials { get; }
    public string PharmacyName { get; }
    public string TodayText => DateTime.Now.ToString("dddd, dd MMMM yyyy");
    public INotificationService Notifications => Ui.Notifications;

    public object? CurrentPage { get => _currentPage; private set => SetProperty(ref _currentPage, value); }
    public string PageTitle { get => _pageTitle; private set => SetProperty(ref _pageTitle, value); }
    public string PageSubtitle { get => _pageSubtitle; private set => SetProperty(ref _pageSubtitle, value); }

    public ICommand NavigateCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand LogoutCommand { get; }
    public ICommand ChangePasswordCommand { get; }

    public Task InitializeAsync() => NavItems.Count > 0 ? NavigateAsync(NavItems[0]) : Task.CompletedTask;

    private async Task NavigateAsync(NavItem item)
    {
        foreach (var n in NavItems) n.IsSelected = ReferenceEquals(n, item);
        var page = (IPageViewModel)_services.GetRequiredService(item.ViewModelType);
        PageTitle = page.Title;
        PageSubtitle = page.Subtitle;
        CurrentPage = page;
        await page.LoadAsync();
    }

    private async Task LogoutAsync()
    {
        if (!Ui.Dialogs.Confirm("Do you want to sign out?", "Sign out")) return;
        await _auth.LogoutAsync();
        _navigator.ShowLogin();
    }
}

public sealed class ChangePasswordViewModel : ViewModelBase
{
    private readonly IAuthService _auth;
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmPassword = string.Empty;

    public ChangePasswordViewModel(ViewModelServices ui, IAuthService auth) : base(ui)
    {
        _auth = auth;
        SaveCommand = new AsyncRelayCommand(SaveAsync);
        CancelCommand = new RelayCommand(() => RequestClose?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? RequestClose;

    public string UserName => Ui.Session.CurrentUser?.Username ?? string.Empty;
    public string CurrentPassword { get => _currentPassword; set => SetProperty(ref _currentPassword, value); }
    public string NewPassword { get => _newPassword; set => SetProperty(ref _newPassword, value); }
    public string ConfirmPassword { get => _confirmPassword; set => SetProperty(ref _confirmPassword, value); }

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    private async Task SaveAsync()
    {
        ClearAllErrors();
        var ok = await RunAsync(() => _auth.ChangePasswordAsync(CurrentPassword, NewPassword, ConfirmPassword), "Password changed successfully.");
        if (ok) RequestClose?.Invoke(this, EventArgs.Empty);
    }
}

public sealed class ReceiptViewModel : ViewModelBase
{
    private readonly IPrintService _print;
    private readonly IPdfExportService _pdf;

    public ReceiptViewModel(ViewModelServices ui, IPrintService print, IPdfExportService pdf, Sale sale) : base(ui)
    {
        _print = print;
        _pdf = pdf;
        Sale = sale;
        Document = print.BuildReceipt(sale);
        PrintCommand = new RelayCommand(Print);
        SavePdfCommand = new AsyncRelayCommand(SavePdfAsync);
    }

    public Sale Sale { get; }
    public System.Windows.Documents.FlowDocument Document { get; }
    public ICommand PrintCommand { get; }
    public ICommand SavePdfCommand { get; }

    private void Print()
    {
        try
        {
            if (_print.PrintReceipt(Sale)) Ui.Notifications.Success("Receipt sent to the printer.");
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Receipt printing failed");
            Ui.Dialogs.ShowError("The receipt could not be printed. Check the printer and try again.");
        }
    }

    private Task SavePdfAsync() => RunAsync(async () =>
    {
        var path = Ui.Dialogs.SaveFile($"Receipt-{Sale.InvoiceNumber}.pdf", "PDF document (*.pdf)|*.pdf");
        if (path is null) return;
        await Task.Run(() => _pdf.ExportReceipt(Sale, path));
        Ui.Dialogs.OpenWithShell(path);
    }, "Receipt saved as PDF.");
}
