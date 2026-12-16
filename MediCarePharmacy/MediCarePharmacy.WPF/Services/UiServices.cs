using System.Diagnostics;
using System.Windows;
using MaterialDesignThemes.Wpf;
using MediCarePharmacy.Models.Entities;
using MediCarePharmacy.WPF.ViewModels;
using MediCarePharmacy.WPF.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace MediCarePharmacy.WPF.Services;

public interface IDialogService
{
    void ShowInfo(string message, string title = "MediCare Pharmacy");
    void ShowWarning(string message, string title = "Please check");
    void ShowError(string message, string title = "Something went wrong");
    bool Confirm(string message, string title = "Please confirm");
    string? SaveFile(string defaultFileName, string filter);
    void OpenWithShell(string path);
    void ShowChangePassword();
    void ShowReceipt(Sale sale);
}

public sealed class DialogService : IDialogService
{
    private readonly IServiceProvider _services;

    public DialogService(IServiceProvider services) => _services = services;

    private static Window? Owner => Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                                    ?? Application.Current?.MainWindow;

    public void ShowInfo(string message, string title = "MediCare Pharmacy") => Show(message, title, MessageBoxImage.Information);
    public void ShowWarning(string message, string title = "Please check") => Show(message, title, MessageBoxImage.Warning);
    public void ShowError(string message, string title = "Something went wrong") => Show(message, title, MessageBoxImage.Error);

    public bool Confirm(string message, string title = "Please confirm")
    {
        var owner = Owner;
        var result = owner is null
            ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
            : MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        return result == MessageBoxResult.Yes;
    }

    public string? SaveFile(string defaultFileName, string filter)
    {
        var dialog = new SaveFileDialog
        {
            FileName = defaultFileName,
            Filter = filter,
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        var owner = Owner;
        var result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return result == true ? dialog.FileName : null;
    }

    public void OpenWithShell(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception)
        {
            ShowInfo($"The file was saved to:\n{path}");
        }
    }

    public void ShowChangePassword()
    {
        var window = _services.GetRequiredService<ChangePasswordWindow>();
        window.Owner = Owner;
        window.ShowDialog();
    }

    public void ShowReceipt(Sale sale)
    {
        var vm = ActivatorUtilities.CreateInstance<ReceiptViewModel>(_services, sale);
        var window = new ReceiptWindow(vm) { Owner = Owner };
        window.ShowDialog();
    }

    private static void Show(string message, string title, MessageBoxImage icon)
    {
        var owner = Owner;
        if (owner is null) MessageBox.Show(message, title, MessageBoxButton.OK, icon);
        else MessageBox.Show(owner, message, title, MessageBoxButton.OK, icon);
    }
}

/// <summary>Non-blocking success messages shown in the Material Design snackbar.</summary>
public interface INotificationService
{
    ISnackbarMessageQueue Queue { get; }
    void Success(string message);
}

public sealed class NotificationService : INotificationService
{
    public ISnackbarMessageQueue Queue { get; } = new SnackbarMessageQueue(TimeSpan.FromSeconds(3));

    public void Success(string message) => Queue.Enqueue(message);
}

/// <summary>Switches between the login window and the main window.</summary>
public interface IAppNavigator
{
    void ShowLogin();
    void ShowMain();
}

public sealed class AppNavigator : IAppNavigator
{
    private readonly IServiceProvider _services;
    private Window? _current;

    public AppNavigator(IServiceProvider services) => _services = services;

    public void ShowLogin() => Swap(_services.GetRequiredService<LoginWindow>());

    public void ShowMain() => Swap(_services.GetRequiredService<MainWindow>());

    private void Swap(Window next)
    {
        var previous = _current;
        _current = next;
        next.Closed += (sender, _) =>
        {
            // Closing the active window (not a swap) exits the application.
            if (ReferenceEquals(sender, _current)) Application.Current.Shutdown();
        };
        Application.Current.MainWindow = next;
        next.Show();
        next.Activate();
        previous?.Close();
    }
}
