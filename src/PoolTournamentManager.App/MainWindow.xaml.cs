using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using PoolTournamentManager.App.Help;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly IServiceProvider _serviceProvider;
    private readonly ThemeService _themeService;
    private DisplayWindow? _displayWindow;
    private readonly BracketTraceClick _bracketClick = new();

    public MainWindow(MainWindowViewModel viewModel, IServiceProvider serviceProvider, ThemeService themeService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _serviceProvider = serviceProvider;
        _themeService = themeService;
        DataContext = _viewModel;
        SourceInitialized += (_, _) => _themeService.ApplyTitleBar(this);
        Closed += (_, _) => _viewModel.Tournament.StopLiveRoundClock();
    }

    /// <summary>Arms a trace click on the operator's bracket: a press on a match box, released
    /// without dragging, selects that match's path. Shares the mouse with drag-to-pan, which captures
    /// the mouse on the same ScrollViewer - hence the preview events.</summary>
    private void BracketScrollViewer_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e) =>
        _bracketClick.Press(e.OriginalSource as DependencyObject, e.GetPosition(BracketScrollViewer), BracketScrollViewer);

    private void BracketScrollViewer_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        _bracketClick.Release(e.GetPosition(BracketScrollViewer), _viewModel.Tournament.SelectMatch);

    private async void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        // The Tournament tab shows the live round's sudden-death countdown, so it ticks from the
        // moment the window is up.
        _viewModel.Tournament.StartLiveRoundClock();
        await _viewModel.LoadPlayersAsync();
        await _viewModel.LoadTeamsAsync();
        await _viewModel.Tournament.InitializeAsync();
        await _viewModel.LoadSelectedPlayerHistoryAsync();

        // Only after the board is loaded: the note names what the record shows was in play, and the
        // banner must not hold up a single tab.
        await _viewModel.LoadRestartNoteAsync();

        // Not awaited: an update check must never hold up the window, and a machine with no network
        // simply gets no notice (see UpdateCheckService - every failure is quiet).
        _ = _viewModel.CheckForUpdatesAsync();
    }

    /// <summary>Opens the export dialog for the tournament on the board, then reports what was
    /// written in the tab's status line.</summary>
    private void ExportButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Tournament.State.ActiveTournament is not { } tournament)
        {
            return;
        }

        var exportViewModel = new ExportViewModel(tournament, _viewModel.Tournament.RoundSheet);
        var dialog = new ExportWindow(exportViewModel, _themeService) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.Tournament.StatusMessage = exportViewModel.StatusMessage;
        }
    }

    private void OpenDisplayWindowButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_displayWindow is null || !_displayWindow.IsLoaded)
        {
            _displayWindow = _serviceProvider.GetRequiredService<DisplayWindow>();
            _displayWindow.Closed += (_, _) => _displayWindow = null;
            _displayWindow.Show();
        }
        else
        {
            _displayWindow.Activate();
        }
    }

    /// <summary>"Fit" zooms so the whole bracket/schedule - however large - fits inside the visible
    /// area, useful for eyeballing a big bracket's overall shape/progress. The round-robin columns
    /// have no precomputed layout size, so their (unscaled) extent is read off the rendered element,
    /// exactly as the Display window does.</summary>
    private void FitBracketButton_OnClick(object sender, RoutedEventArgs e)
    {
        var tournament = _viewModel.Tournament;
        if (tournament.ShowFlatRounds)
        {
            tournament.FitToViewport(
                RoundRobinContent.ActualWidth, RoundRobinContent.ActualHeight,
                RoundRobinScrollViewer.ViewportWidth, RoundRobinScrollViewer.ViewportHeight);
        }
        else
        {
            tournament.FitBracketToViewport(BracketScrollViewer.ViewportWidth, BracketScrollViewer.ViewportHeight);
        }
    }

    // ----- Players tab: create/edit in a modal window, multi-select delete with confirmation -----

    private async void NewPlayerButton_OnClick(object sender, RoutedEventArgs e)
    {
        var editor = new PlayerEditorViewModel { Title = "New Player" };
        editor.Reset();
        if (ShowPlayerEditor(editor))
        {
            await _viewModel.CreatePlayerAsync(editor);
        }
    }

    private async void EditPlayerButton_OnClick(object sender, RoutedEventArgs e)
    {
        await EditSelectedPlayerAsync();
    }

    private async void PlayersGrid_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        await EditSelectedPlayerAsync();
    }

    /// <summary>Shows the selected player's season drill-down in the panel beside the grid.</summary>
    private async void PlayersGrid_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        await _viewModel.LoadSelectedPlayerHistoryAsync();
    }

    private async Task EditSelectedPlayerAsync()
    {
        var target = _viewModel.SelectedPlayer;
        if (target is null)
        {
            _viewModel.StatusMessage = "Select a player to edit.";
            return;
        }

        var editor = new PlayerEditorViewModel { Title = "Edit Player" };
        editor.LoadFrom(target);
        if (ShowPlayerEditor(editor))
        {
            await _viewModel.UpdatePlayerAsync(target, editor);
        }
    }

    private bool ShowPlayerEditor(PlayerEditorViewModel editor)
    {
        var window = new PlayerEditorWindow(editor, _themeService) { Owner = this };
        return window.ShowDialog() == true;
    }

    private async void DeletePlayersButton_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = PlayersGrid.SelectedItems.Cast<Player>().ToList();
        if (selected.Count == 0)
        {
            _viewModel.StatusMessage = "Select one or more players to delete.";
            return;
        }

        if (Confirm(
                selected.Count == 1
                    ? $"Delete player \"{selected[0].FullName}\"?\n\nThis cannot be undone."
                    : $"Delete these {selected.Count} players?\n\n{string.Join("\n", selected.Select(p => p.FullName))}\n\nThis cannot be undone."))
        {
            await _viewModel.DeletePlayersAsync(selected);
        }
    }

    /// <summary>
    /// Opens the merge window with the selected row offered as the one to merge away - that row is
    /// what the director has just noticed is a duplicate. The window names both rows and what moves
    /// before anything is written.
    /// </summary>
    private async void MergePlayersButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Players.Count < 2)
        {
            _viewModel.StatusMessage = "Add at least two players before merging.";
            return;
        }

        var merge = new PlayerMergeViewModel(_viewModel.Players.ToList(), _viewModel.SelectedPlayer);
        var window = new PlayerMergeWindow(merge, _themeService) { Owner = this };
        if (window.ShowDialog() == true && merge.KeepPlayer is { } keep && merge.DuplicatePlayer is { } duplicate)
        {
            await _viewModel.MergePlayersAsync(keep, duplicate);
        }
    }

    // ----- Teams tab: same pattern as Players -----

    private async void NewTeamButton_OnClick(object sender, RoutedEventArgs e)
    {
        var editor = new TeamEditorViewModel { Title = "New Team" };
        editor.Reset();
        if (ShowTeamEditor(editor))
        {
            await _viewModel.CreateTeamAsync(editor);
        }
    }

    private async void EditTeamButton_OnClick(object sender, RoutedEventArgs e)
    {
        await EditSelectedTeamAsync();
    }

    private async void TeamsGrid_OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        await EditSelectedTeamAsync();
    }

    private async Task EditSelectedTeamAsync()
    {
        var target = _viewModel.SelectedTeam;
        if (target is null)
        {
            _viewModel.StatusMessage = "Select a team to edit.";
            return;
        }

        var editor = new TeamEditorViewModel { Title = "Edit Team" };
        editor.LoadFrom(target);
        if (ShowTeamEditor(editor))
        {
            await _viewModel.UpdateTeamAsync(target, editor);
        }
    }

    private bool ShowTeamEditor(TeamEditorViewModel editor)
    {
        var window = new TeamEditorWindow(editor, _themeService) { Owner = this };
        return window.ShowDialog() == true;
    }

    private async void DeleteTeamsButton_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = TeamsGrid.SelectedItems.Cast<Team>().ToList();
        if (selected.Count == 0)
        {
            _viewModel.StatusMessage = "Select one or more teams to delete.";
            return;
        }

        if (Confirm(
                selected.Count == 1
                    ? $"Delete team \"{selected[0].Name}\"?\n\nThis cannot be undone."
                    : $"Delete these {selected.Count} teams?\n\n{string.Join("\n", selected.Select(t => t.Name))}\n\nThis cannot be undone."))
        {
            await _viewModel.DeleteTeamsAsync(selected);
        }
    }

    // ----- Tournament tab: delete the selected tournament, with confirmation -----

    private async void DeleteTournamentButton_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = _viewModel.Tournament.SelectedTournamentSummary;
        if (selected is null)
        {
            return;
        }

        if (Confirm($"Permanently delete tournament \"{selected.Name}\"?\n\n" +
                    "This removes its bracket, matches, tables and entrant list. " +
                    "Players and teams are not deleted. This cannot be undone."))
        {
            await _viewModel.Tournament.DeleteTournamentAsync(selected);
        }
    }

    // ----- Tournament tab: archive / restore the selected tournament, with confirmation -----

    private async void ArchiveTournamentButton_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = _viewModel.Tournament.SelectedTournamentSummary;
        if (selected is null)
        {
            return;
        }

        if (Confirm($"Archive tournament \"{selected.Name}\"?\n\n" +
                    "Its bracket, matches and results are kept. It is just taken out of the list - " +
                    "pick Archived in the Status filter to see it again or restore it. Nothing is deleted."))
        {
            await _viewModel.Tournament.ArchiveTournamentAsync(selected);
        }
    }

    private async void RestoreTournamentButton_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = _viewModel.Tournament.SelectedTournamentSummary;
        if (selected is null)
        {
            return;
        }

        await _viewModel.Tournament.RestoreTournamentAsync(selected);
    }

    // ----- Tournament tab: duplicate the selected tournament as next week's setup -----

    private async void DuplicateTournamentButton_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = _viewModel.Tournament.SelectedTournamentSummary;
        if (selected is null)
        {
            return;
        }

        await _viewModel.Tournament.DuplicateTournamentAsync(selected);
    }

    /// <summary>Reopens the selected NotStarted tournament on the Tournament Settings tab for
    /// editing - only visible while CanEditSelectedTournament is true.</summary>
    private void EditTournamentButton_OnClick(object sender, RoutedEventArgs e)
    {
        var selected = _viewModel.Tournament.SelectedTournamentSummary;
        if (selected is null)
        {
            return;
        }

        _viewModel.Tournament.BeginEditTournament(selected);
        _viewModel.SelectedTabIndex = 3;
    }

    /// <summary>Opens the selected tournament's money for editing - entry fee, host cut and paid
    /// places, at any status (see CanEditTournamentMoney). Saving writes the money alone, so a
    /// running or finished event keeps its bracket and every result.</summary>
    private async void MoneyButton_OnClick(object sender, RoutedEventArgs e)
    {
        var editor = await _viewModel.Tournament.BeginMoneyEditAsync();
        if (editor is null)
        {
            _viewModel.StatusMessage = "Pick a tournament to change its entry fee and prizes.";
            return;
        }

        var window = new TournamentMoneyWindow(editor, _themeService) { Owner = this };
        if (window.ShowDialog() != true)
        {
            return;
        }

        var saved = await _viewModel.Tournament.SaveMoneySettingsAsync(editor);
        if (saved is not null)
        {
            _viewModel.StatusMessage = saved;
        }
    }

    // ----- Contextual help: each tab's "?" button opens a modal guide for that tab -----

    /// <summary>Opens the contextual help modal for the tab whose "?" button was clicked. The topic
    /// is carried in the button's Tag (set in XAML to a HelpTopic name), keeping one handler for all
    /// four tabs.</summary>
    private void HelpButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } &&
            Enum.TryParse<HelpTopic>(tag, out var topic))
        {
            var window = new HelpWindow(topic, _themeService) { Owner = this };
            window.ShowDialog();
        }
    }

    /// <summary>Opens the app-wide About modal. The button lives in the header, so this is reachable
    /// from every tab.</summary>
    /// <summary>Opens the app-wide Backup manager: timestamped copies plus restore. Header-level, like
    /// About, because it applies to all data rather than one tab.</summary>
    private void BackupsButton_OnClick(object sender, RoutedEventArgs e)
    {
        var viewModel = new BackupsViewModel(
            new DatabaseBackupService(PoolTournamentDbContextFactory.GetDefaultDatabasePath()));
        var window = new BackupWindow(viewModel, _themeService) { Owner = this };
        window.ShowDialog();
    }

    private void AboutButton_OnClick(object sender, RoutedEventArgs e)
    {
        var window = new AboutWindow(_themeService) { Owner = this };
        window.ShowDialog();
    }

    /// <summary>Opens the newer release's page - the same browser launch the About link uses.</summary>
    private void UpdateButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.UpdateUrl is not { } url)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _viewModel.StatusMessage = $"Couldn't open the release page: {ex.Message}";
        }
    }

    private bool Confirm(string message) =>
        MessageBox.Show(this, message, "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning)
            == MessageBoxResult.Yes;
}
