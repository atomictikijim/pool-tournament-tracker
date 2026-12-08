using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PoolTournamentManager.Core.Interfaces;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App;

public partial class App : Application
{
    private const string MainWindowTitle = "Pool Tournament Manager";

    private readonly Services.SingleInstanceGuard _singleInstance = new();
    private ServiceProvider? _serviceProvider;
    private IServiceScope? _appScope;
    private Services.ThemeService? _themeService;

    protected override void OnStartup(StartupEventArgs e)
    {
        // One copy at a time, and this comes first: a second launch must not even take the startup
        // backup or run migrations, because two processes writing one tournaments.db is what this
        // prevents. The second copy brings the running window forward and quits.
        if (!_singleInstance.TryAcquire(Services.SingleInstanceGuard.DefaultName))
        {
            Services.RunningInstanceWindow.Focus(
                Process.GetCurrentProcess().ProcessName, MainWindowTitle, TimeSpan.FromSeconds(5));
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();
        _appScope = _serviceProvider.CreateScope();

        // Copy the database before migrations touch it: a bad migration is the one failure that
        // would take the season's data with it. A backup problem must never block startup, so
        // TryCreateStartupBackup logs and continues.
        TryCreateStartupBackup();

        var dbContext = _appScope.ServiceProvider.GetRequiredService<PoolTournamentDbContext>();
        dbContext.Database.Migrate();

        base.OnStartup(e);

        _themeService = _appScope.ServiceProvider.GetRequiredService<Services.ThemeService>();
        _themeService.Start();

        var mainWindow = _appScope.ServiceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    private static void ConfigureServices(ServiceCollection services)
    {
        var databasePath = PoolTournamentDbContextFactory.GetDefaultDatabasePath();

        // Singleton, not Scoped: TournamentStateService (a singleton) holds an ITournamentRepository
        // for the app's whole lifetime, and every ViewModel needs to share that exact same tracked
        // DbContext. With the default Scoped lifetime, the DI container gives a singleton consumer's
        // own scoped dependency a *different* instance than one resolved directly elsewhere in the
        // same object graph ("captive dependency") - two different DbContexts silently split the
        // tracked entity graph, so mutations made through State.ActiveTournament (loaded via one
        // context) never get detected as changes when saved through the other.
        services.AddDbContext<PoolTournamentDbContext>(
            options => options.UseSqlite($"Data Source={databasePath}"),
            contextLifetime: ServiceLifetime.Singleton,
            optionsLifetime: ServiceLifetime.Singleton);

        services.AddSingleton<IPlayerRepository, PlayerRepository>();
        services.AddSingleton<ITeamRepository, TeamRepository>();
        services.AddSingleton<ITournamentRepository, TournamentRepository>();
        services.AddSingleton<BracketGenerationService>();
        services.AddSingleton<RoundRobinSchedulingService>();
        services.AddSingleton<RingGameService>();
        services.AddSingleton<ChipGameService>();
        services.AddSingleton<Services.TournamentStateService>();
        services.AddSingleton<Services.ThemeService>();
        // Prompts that guard a view-model action (e.g. stopping a match in progress by reopening its
        // feeder). Injected rather than called inline so the decision is testable without a window.
        services.AddSingleton<Services.IUserConfirmation, Services.MessageBoxUserConfirmation>();
        services.AddTransient<ViewModels.TournamentViewModel>();
        services.AddTransient<ViewModels.MainWindowViewModel>();
        services.AddTransient<ViewModels.DisplayWindowViewModel>();
        services.AddTransient<MainWindow>();
        services.AddTransient<DisplayWindow>();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogException(e.Exception);
        MessageBox.Show(
            $"An unexpected error occurred:\n\n{GetDeepestMessage(e.Exception)}",
            "Pool Tournament Manager - Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception;
        if (exception is not null)
        {
            LogException(exception);
        }
        MessageBox.Show(
            $"A fatal error occurred:\n\n{(exception is null ? "Unknown error" : GetDeepestMessage(exception))}",
            "Pool Tournament Manager - Fatal Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private static string GetDeepestMessage(Exception exception)
    {
        var current = exception;
        while (current.InnerException is not null)
        {
            current = current.InnerException;
        }
        return current.Message;
    }

    /// <summary>Timestamped copy in %LOCALAPPDATA%\PoolTournamentManager\backups (never throws).</summary>
    private static void TryCreateStartupBackup()
    {
        try
        {
            var databasePath = PoolTournamentDbContextFactory.GetDefaultDatabasePath();
            new DatabaseBackupService(databasePath).CreateBackup();
        }
        catch (Exception ex)
        {
            LogException(ex);
        }
    }

    private static void LogException(Exception exception)
    {
        try
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PoolTournamentManager", "logs");
            Directory.CreateDirectory(logDirectory);
            var logPath = Path.Combine(logDirectory, "error.log");
            File.AppendAllText(logPath, $"{DateTime.Now:O}{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 80)}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never throw.
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstance.Dispose();
        _themeService?.Stop();
        _appScope?.Dispose();
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}
