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
    private readonly Services.BackupSchedule _backupSchedule = new(Services.BackupSchedule.DefaultInterval);
    private ServiceProvider? _serviceProvider;
    private IServiceScope? _appScope;
    private Services.ThemeService? _themeService;
    private DispatcherTimer? _backupTimer;
    private bool _backupRunning;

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

        var versionMarker = new Services.AppVersionMarker();
        var currentVersion = AppVersion.Label;
        var versionChanged = !string.Equals(
            versionMarker.Read(), currentVersion, StringComparison.Ordinal);

        // Copy the database before migrations touch it: a bad migration is the one failure that
        // would take the season's data with it. A backup problem must never block startup, so the
        // copy logs and continues. When the recorded version differs, the copy is marked with the
        // version that is about to open it and ordinary pruning never deletes it; other starts take
        // the ordinary startup copy.
        var backedUp = versionChanged
            ? TryTakePreUpgradeBackup(currentVersion)
            : TryTakeBackup();
        if (backedUp)
        {
            _backupSchedule.MarkTaken(DateTime.UtcNow);
        }

        var dbContext = _appScope.ServiceProvider.GetRequiredService<PoolTournamentDbContext>();
        dbContext.Database.Migrate();

        // Record the version only after the migration worked, so a failed upgrade tries the
        // protected backup again on the next start.
        if (versionChanged)
        {
            versionMarker.Write(currentVersion);
        }

        base.OnStartup(e);

        _themeService = _appScope.ServiceProvider.GetRequiredService<Services.ThemeService>();
        _themeService.Start();

        var mainWindow = _appScope.ServiceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();

        // The startup copy protects the state the app opened with; a copy every few minutes protects
        // the tournament being run in it.
        StartPeriodicBackups();
    }

    /// <summary>
    /// Checks once a minute whether a copy is due. The copy itself runs off the UI thread so a large
    /// database never stutters a click, and two ticks can't overlap.
    /// </summary>
    private void StartPeriodicBackups()
    {
        _backupTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _backupTimer.Tick += (_, _) => TryRunPeriodicBackup();
        _backupTimer.Start();
    }

    private async void TryRunPeriodicBackup()
    {
        if (_backupRunning || !_backupSchedule.ShouldTake(DateTime.UtcNow))
        {
            return;
        }

        _backupRunning = true;
        try
        {
            var taken = await Task.Run(TryTakeBackup);
            if (taken)
            {
                _backupSchedule.MarkTaken(DateTime.UtcNow);
            }
        }
        finally
        {
            _backupRunning = false;
        }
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
        // The small file that tells the next start whether this run closed cleanly (see
        // MainWindowViewModel.LoadRestartNoteAsync and OnExit below).
        services.AddSingleton<Services.SessionMarker>();
        // Prompts that guard a view-model action (e.g. stopping a match in progress by reopening its
        // feeder). Injected rather than called inline so the decision is testable without a window.
        services.AddSingleton<Services.IUserConfirmation, Services.MessageBoxUserConfirmation>();
        // One shared HttpClient for the startup update check (the factory keeps its own 6 s timeout).
        services.AddSingleton<Services.IUpdateCheckService>(_ => new Services.UpdateCheckService());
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

    /// <summary>Protected "before this version" copy in %LOCALAPPDATA%\PoolTournamentManager\backups
    /// (never throws). Returns true when a copy was written.</summary>
    private static bool TryTakePreUpgradeBackup(string version)
    {
        try
        {
            var databasePath = PoolTournamentDbContextFactory.GetDefaultDatabasePath();
            return new DatabaseBackupService(databasePath).CreatePreUpgradeBackup(version) is not null;
        }
        catch (Exception ex)
        {
            LogException(ex);
            return false;
        }
    }

    /// <summary>Timestamped copy in %LOCALAPPDATA%\PoolTournamentManager\backups (never throws).
    /// Returns true when a copy was written.</summary>
    private static bool TryTakeBackup()
    {
        try
        {
            var databasePath = PoolTournamentDbContextFactory.GetDefaultDatabasePath();
            new DatabaseBackupService(databasePath).CreateBackup();
            return true;
        }
        catch (Exception ex)
        {
            LogException(ex);
            return false;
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
        // The session's last state, taken before anything is disposed: closing the app is exactly the
        // moment the last few results would otherwise sit only in the live file.
        _backupTimer?.Stop();
        TryTakeBackup();

        // A normal exit removes the session marker, so the next start stays quiet. A marker left on
        // disk is what makes the restart note appear.
        try
        {
            _appScope?.ServiceProvider.GetService<Services.SessionMarker>()?.Clear();
        }
        catch
        {
            // Leaving the marker only costs one unnecessary note next time.
        }

        _singleInstance.Dispose();
        _themeService?.Stop();
        _appScope?.Dispose();
        _serviceProvider?.Dispose();
        base.OnExit(e);
    }
}
