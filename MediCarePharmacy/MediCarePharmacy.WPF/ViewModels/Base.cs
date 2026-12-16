using System.Collections;
using System.ComponentModel;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MediCarePharmacy.Business.Interfaces;
using MediCarePharmacy.Models.Exceptions;
using MediCarePharmacy.WPF.Services;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.WPF.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        OnPropertyValueChanged(propertyName);
        return true;
    }

    protected virtual void OnPropertyValueChanged(string? propertyName) { }
}

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute()) { }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);
}

/// <summary>Async command that prevents double execution (e.g. double-clicking "Complete Sale").</summary>
public sealed class AsyncRelayCommand : ICommand
{
    /// <summary>Last-resort handler for exceptions that escape a command (set by App).</summary>
    public static Action<Exception>? UnhandledException { get; set; }

    private readonly Func<object?, Task> _execute;
    private readonly Func<object?, bool>? _canExecute;
    private bool _isRunning;

    public AsyncRelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute()) { }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke(parameter) ?? true);

    public async void Execute(object? parameter)
    {
        if (_isRunning) return;
        _isRunning = true;
        CommandManager.InvalidateRequerySuggested();
        try
        {
            await _execute(parameter);
        }
        catch (Exception ex)
        {
            UnhandledException?.Invoke(ex);
        }
        finally
        {
            _isRunning = false;
            CommandManager.InvalidateRequerySuggested();
        }
    }
}

/// <summary>Services every view model needs, bundled to keep constructors short.</summary>
public sealed class ViewModelServices
{
    public ViewModelServices(IDialogService dialogs, INotificationService notifications, ILoggerFactory loggerFactory,
        IAuthorizationService authorization, ISessionService session)
    {
        Dialogs = dialogs;
        Notifications = notifications;
        LoggerFactory = loggerFactory;
        Authorization = authorization;
        Session = session;
    }

    public IDialogService Dialogs { get; }
    public INotificationService Notifications { get; }
    public ILoggerFactory LoggerFactory { get; }
    public IAuthorizationService Authorization { get; }
    public ISessionService Session { get; }
}

/// <summary>A page shown in the main content area.</summary>
public interface IPageViewModel
{
    string Title { get; }
    string Subtitle { get; }
    Task LoadAsync();
}

/// <summary>
/// Base view model: busy state, field-level validation (INotifyDataErrorInfo) and a single
/// RunAsync wrapper that turns exceptions into friendly messages and logs technical details.
/// </summary>
public abstract class ViewModelBase : ObservableObject, INotifyDataErrorInfo
{
    private readonly Dictionary<string, List<string>> _errors = new();
    private bool _isBusy;
    private string? _formError;

    protected ViewModelBase(ViewModelServices ui)
    {
        Ui = ui;
        Logger = ui.LoggerFactory.CreateLogger(GetType());
    }

    protected ViewModelServices Ui { get; }
    protected ILogger Logger { get; }

    public bool IsBusy
    {
        get => _isBusy;
        protected set => SetProperty(ref _isBusy, value);
    }

    /// <summary>Summary message shown at the top of a form when validation fails.</summary>
    public string? FormError
    {
        get => _formError;
        protected set => SetProperty(ref _formError, value);
    }

    public bool HasErrors => _errors.Count > 0;
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;

    public IEnumerable GetErrors(string? propertyName)
        => propertyName is not null && _errors.TryGetValue(propertyName, out var list) ? list : Array.Empty<string>();

    protected void SetErrors(IReadOnlyDictionary<string, string> errors)
    {
        ClearAllErrors();
        var unbound = new List<string>();
        foreach (var (property, message) in errors)
        {
            if (GetType().GetProperty(property) is null)
            {
                unbound.Add(message);
                continue;
            }
            _errors[property] = new List<string> { message };
            ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(property));
        }
        OnPropertyChanged(nameof(HasErrors));
        FormError = unbound.Count > 0
            ? string.Join(Environment.NewLine, unbound)
            : "Please correct the highlighted fields.";
    }

    protected void ClearAllErrors()
    {
        var keys = _errors.Keys.ToList();
        _errors.Clear();
        foreach (var key in keys) ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(key));
        FormError = null;
        OnPropertyChanged(nameof(HasErrors));
    }

    protected override void OnPropertyValueChanged(string? propertyName)
    {
        if (propertyName is not null && _errors.Remove(propertyName))
        {
            ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
            OnPropertyChanged(nameof(HasErrors));
            if (_errors.Count == 0) FormError = null;
        }
    }

    protected bool Can(MediCarePharmacy.Models.Enums.Permission permission) => Ui.Authorization.HasPermission(permission);

    /// <summary>Runs an operation with consistent busy-state, error handling and logging.</summary>
    protected async Task<bool> RunAsync(Func<Task> action, string? successMessage = null)
    {
        if (IsBusy) return false;
        IsBusy = true;
        try
        {
            await action();
            if (successMessage is not null) Ui.Notifications.Success(successMessage);
            return true;
        }
        catch (ValidationFailedException ex)
        {
            SetErrors(ex.Errors);
            return false;
        }
        catch (BusinessRuleException ex)
        {
            Logger.LogInformation("Business rule: {Message}", ex.Message);
            Ui.Dialogs.ShowWarning(ex.Message);
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.LogWarning("Access denied for user {UserId}: {Message}", Ui.Session.CurrentUserId, ex.Message);
            Ui.Dialogs.ShowWarning(ex.Message, "Access denied");
            return false;
        }
        catch (DbException ex)
        {
            Logger.LogError(ex, "Database error in {ViewModel}", GetType().Name);
            Ui.Dialogs.ShowError("A database error occurred. Please check that SQL Server is running and try again.\nTechnical details were written to the log file.");
            return false;
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Unexpected error in {ViewModel}", GetType().Name);
            Ui.Dialogs.ShowError("An unexpected error occurred. Technical details were written to the log file.");
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>Base for pages in the main window.</summary>
public abstract class PageViewModel : ViewModelBase, IPageViewModel
{
    protected PageViewModel(ViewModelServices ui) : base(ui) { }

    public abstract string Title { get; }
    public abstract string Subtitle { get; }

    public Task LoadAsync() => RunAsync(LoadCoreAsync);

    protected abstract Task LoadCoreAsync();
}

/// <summary>Simple label/value pair for combo boxes.</summary>
public sealed record Option<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
