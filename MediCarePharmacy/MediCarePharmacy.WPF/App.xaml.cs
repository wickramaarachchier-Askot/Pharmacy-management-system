using System.Windows;
using System.Windows.Threading;
using MediCarePharmacy.Business;
using MediCarePharmacy.Data;
using MediCarePharmacy.Models.Interfaces;
using MediCarePharmacy.WPF.Helpers;
using MediCarePharmacy.WPF.Services;
using MediCarePharmacy.WPF.ViewModels;
using MediCarePharmacy.WPF.Views;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediCarePharmacy.WPF;

/// <summary>
/// Composition root: loads configuration, registers every layer in the DI container,
/// installs global exception handlers and opens the login window.
/// </summary>
public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;
    private ILogger<App>? _logger;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            Services = ConfigureServices();
        }
        catch (Exception ex)
        {
            MessageBox.Show("MediCare could not start because the configuration is invalid.\n\n" + ex.Message +
                            "\n\nCheck appsettings.json (ConnectionStrings:MediCareDb).",
                "MediCare Pharmacy", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
            return;
        }

        _logger = Services.GetRequiredService<ILogger<App>>();
        _logger.LogInformation("MediCare Pharmacy started");

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _logger.LogError(args.Exception, "Unobserved task exception");
            args.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _logger.LogCritical(args.ExceptionObject as Exception, "Fatal unhandled exception");

        AsyncRelayCommand.UnhandledException = ex =>
        {
            _logger.LogError(ex, "Unhandled exception in command");
            Services.GetRequiredService<IDialogService>()
                .ShowError("An unexpected error occurred. Technical details were written to the log file.");
        };

        Services.GetRequiredService<IAppNavigator>().ShowLogin();
    }

    private static IServiceProvider ConfigureServices()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false)
            .AddEnvironmentVariables(prefix: "MEDICARE_")
            .Build();

        var connectionString = configuration.GetConnectionString("MediCareDb")
                               ?? throw new InvalidOperationException("Connection string 'MediCareDb' is missing.");
        var minimumLevel = Enum.TryParse<LogLevel>(configuration["Logging:MinimumLevel"], out var level) ? level : LogLevel.Information;

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(minimumLevel);
            builder.AddDebug();
            builder.AddProvider(new FileLoggerProvider(FileLoggerProvider.DefaultDirectory, minimumLevel));
        });

        // Data layer
        services.AddSingleton(DataRegistrations.CreateConnectionFactory(connectionString));
        foreach (var (service, implementation) in DataRegistrations.Repositories())
            services.AddSingleton(service, implementation);

        // Business layer
        services.AddSingleton<IClock, SystemClock>();
        foreach (var (service, implementation) in BusinessRegistrations.Services())
            services.AddSingleton(service, implementation);

        // Presentation services
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<IAppNavigator, AppNavigator>();
        services.AddSingleton<IPrintService, PrintService>();
        services.AddSingleton<ViewModelServices>();

        // View models (new instance each time a page is opened)
        services.AddTransient<LoginViewModel>();
        services.AddTransient<MainViewModel>();
        services.AddTransient<ChangePasswordViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<PosViewModel>();
        services.AddTransient<MedicinesViewModel>();
        services.AddTransient<BatchesViewModel>();
        services.AddTransient<CategoriesViewModel>();
        services.AddTransient<SuppliersViewModel>();
        services.AddTransient<PurchasesViewModel>();
        services.AddTransient<CustomersViewModel>();
        services.AddTransient<ReportsViewModel>();
        services.AddTransient<UsersViewModel>();
        services.AddTransient<SettingsViewModel>();

        // Windows
        services.AddTransient<LoginWindow>();
        services.AddTransient<MainWindow>();
        services.AddTransient<ChangePasswordWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger?.LogError(e.Exception, "Unhandled UI exception");
        MessageBox.Show("An unexpected error occurred. Technical details were written to the log file:\n" + FileLoggerProvider.DefaultDirectory,
            "MediCare Pharmacy", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _logger?.LogInformation("MediCare Pharmacy closed");
        (Services as IDisposable)?.Dispose();
        base.OnExit(e);
    }
}
