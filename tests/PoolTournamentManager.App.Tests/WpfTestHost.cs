using System.Windows;
using System.Windows.Threading;
using PoolTournamentManager.App.Converters;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Hosts one STA thread with the app's real resource set (its palette, theme and converters), so a
/// test can open a window the way the app opens it instead of reading its markup. WPF allows only
/// one Application per test run, so this is shared through <see cref="WpfCollection"/>.
/// </summary>
public sealed class WpfTestHost : IDisposable
{
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private Dispatcher? _dispatcher;

    public WpfTestHost()
    {
        _thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadAppResources(app);
            _dispatcher = Dispatcher.CurrentDispatcher;
            _ready.Set();
            Dispatcher.Run();
            app.Shutdown();
        })
        {
            IsBackground = true
        };
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.Start();

        if (!_ready.Wait(TimeSpan.FromSeconds(30)) || _dispatcher is null)
        {
            throw new InvalidOperationException("The WPF test thread did not start.");
        }
    }

    /// <summary>Runs a test body on the window's own thread and rethrows whatever it throws.</summary>
    public void Run(Action action)
    {
        if (_dispatcher is null)
        {
            throw new ObjectDisposedException(nameof(WpfTestHost));
        }

        _dispatcher.Invoke(action);
    }

    /// <summary>Lets layout, bindings and the dispatcher's queued work finish, so the window is
    /// settled before it is read. Call it from inside <see cref="Run"/>, on the same thread.</summary>
    public static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    public void Dispose()
    {
        _dispatcher?.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(10));
        _ready.Dispose();
    }

    /// <summary>The same resource set App.xaml merges, pointed at the App assembly - a Window's
    /// StaticResource converters and DynamicResource brushes need it before the window is loaded.</summary>
    private static void LoadAppResources(Application app)
    {
        var resources = app.Resources;
        resources.MergedDictionaries.Add(Component("Themes/Palette.Light.xaml"));
        resources.MergedDictionaries.Add(Component("Themes/Generic.xaml"));
        resources.MergedDictionaries.Add(Component("Themes/BracketTemplates.xaml"));
        resources["EnumEqualsConverter"] = new EnumEqualsConverter();
        resources["CountToVisibilityConverter"] = new CountToVisibilityConverter();
        resources["NonEmptyToVisibilityConverter"] = new NonEmptyToVisibilityConverter();
        resources["NotNullToBoolConverter"] = new NotNullToBoolConverter();
        resources["BoolToVisibilityConverter"] = new System.Windows.Controls.BooleanToVisibilityConverter();
    }

    private static ResourceDictionary Component(string relativePath) =>
        new()
        {
            Source = new Uri($"pack://application:,,,/PoolTournamentManager.App;component/{relativePath}")
        };
}

/// <summary>The windows this harness opens share one Application, so these tests run apart from the
/// rest and one after another.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class WpfCollection : ICollectionFixture<WpfTestHost>
{
    public const string Name = "WPF window";
}
