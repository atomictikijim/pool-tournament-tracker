using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Interfaces;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly IPlayerRepository _playerRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly ITournamentRepository _tournamentRepository;
    private readonly IUpdateCheckService _updateCheck;
    private readonly SessionMarker _sessionMarker;
    private int _historyLoadVersion;

    public ObservableCollection<Player> Players { get; } = new();

    public ObservableCollection<Team> Teams { get; } = new();

    public TournamentViewModel Tournament { get; }

    public ThemeService Theme { get; }

    [ObservableProperty]
    private Player? _selectedPlayer;

    /// <summary>The selected player's season drill-down, or null while nothing is selected.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPlayerHistory))]
    [NotifyPropertyChangedFor(nameof(ShowPlayerHistoryHint))]
    private PlayerHistoryViewModel? _playerHistory;

    public bool HasPlayerHistory => PlayerHistory is not null;

    public bool ShowPlayerHistoryHint => PlayerHistory is null;

    [ObservableProperty]
    private Team? _selectedTeam;

    [ObservableProperty]
    private string? _statusMessage;

    /// <summary>"Update v0.80 available" once a newer release is published, or null. The header
    /// shows its button only while this has a value.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpdateNotice))]
    private string? _updateNotice;

    /// <summary>The published release's page - what the update button opens.</summary>
    [ObservableProperty]
    private string? _updateUrl;

    public bool HasUpdateNotice => UpdateNotice is not null;

    /// <summary>
    /// "The app did not shut down. It started on ... Here is what the record says was in play." -
    /// shown in the banner above the tabs when the last run was cut short. Null when the last run
    /// closed normally, or once the director dismisses the note.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRestartNote))]
    private string? _restartHeadline;

    /// <summary>One line per tournament or match that was in play when the last run ended.</summary>
    public ObservableCollection<string> RestartInPlayLines { get; } = new();

    /// <summary>The sentences under the list: what to compare and where the repair is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRestartNote))]
    private string? _restartCheckText;

    public bool HasRestartNote => RestartHeadline is not null;

    /// <summary>Index of the selected tab on the main window's TabControl (0=Players, 1=Teams,
    /// 2=Tournament, 3=Tournament Settings). Set from code-behind when "Edit Tournament" is
    /// clicked, and automatically to 2 whenever a tournament is created or saved (see
    /// TournamentViewModel.TournamentReady) so the operator lands on the tournament they just
    /// built without an extra manual click.</summary>
    [ObservableProperty]
    private int _selectedTabIndex;

    public MainWindowViewModel(
        IPlayerRepository playerRepository,
        ITeamRepository teamRepository,
        ITournamentRepository tournamentRepository,
        TournamentViewModel tournamentViewModel,
        ThemeService themeService,
        IUpdateCheckService? updateCheck = null,
        SessionMarker? sessionMarker = null)
    {
        _playerRepository = playerRepository;
        _teamRepository = teamRepository;
        _tournamentRepository = tournamentRepository;
        _updateCheck = updateCheck ?? new UpdateCheckService();
        _sessionMarker = sessionMarker ?? new SessionMarker();
        Tournament = tournamentViewModel;
        Theme = themeService;
        Tournament.TournamentReady += () => SelectedTabIndex = 2;
    }

    /// <summary>
    /// Marks this run as open and, when the last one never closed, reads the saved state into the
    /// banner: what was in play, and what to check. A read that fails leaves no banner - the note is
    /// a courtesy at startup, so it must never be the reason the app does not open.
    /// </summary>
    public async Task LoadRestartNoteAsync()
    {
        var previousRunStarted = _sessionMarker.Begin(DateTime.UtcNow);
        if (previousRunStarted is null)
        {
            return;
        }

        RestartNote note;
        try
        {
            var tournaments = await _tournamentRepository.GetIntegritySnapshotAsync();
            note = RestartNoteBuilder.Build(tournaments, previousRunStarted.Value);
        }
        catch
        {
            return;
        }

        RestartInPlayLines.Clear();
        foreach (var line in note.InPlay)
        {
            RestartInPlayLines.Add(line);
        }

        RestartCheckText = string.Join(" ", note.Check);
        RestartHeadline = note.Headline;
    }

    /// <summary>Puts the restart banner away for the rest of this run.</summary>
    [RelayCommand]
    public void DismissRestartNote()
    {
        RestartHeadline = null;
        RestartCheckText = null;
        RestartInPlayLines.Clear();
    }

    /// <summary>
    /// Asks the published releases whether a newer version exists. Runs in the background at
    /// startup; an offline machine, a timeout or a broken answer leaves the header exactly as it
    /// was, because only a definitive answer is worth telling the user about. A definite "up to
    /// date" clears an earlier notice (the app was updated and reopened, say).
    /// </summary>
    public async Task CheckForUpdatesAsync()
    {
        var result = await _updateCheck.CheckAsync(AppVersion.Current);

        switch (result.Status)
        {
            case UpdateCheckStatus.UpdateAvailable when !string.IsNullOrWhiteSpace(result.ReleaseUrl):
                UpdateUrl = result.ReleaseUrl;
                UpdateNotice = $"Update v{result.LatestTag} available";
                break;
            case UpdateCheckStatus.UpToDate:
                UpdateNotice = null;
                UpdateUrl = null;
                break;
        }
    }

    /// <summary>
    /// Reloads the season drill-down for the selected player. The history is read on demand rather
    /// than cached, so a result finished on the Tournament tab shows up as soon as the player is
    /// selected again or the Players tab is opened. Version-guarded: a slow read for an earlier
    /// selection can never overwrite a newer one.
    /// </summary>
    public async Task LoadSelectedPlayerHistoryAsync()
    {
        var version = ++_historyLoadVersion;
        var player = SelectedPlayer;
        if (player is null)
        {
            PlayerHistory = null;
            return;
        }

        var tournaments = await _tournamentRepository.GetHistoryAsync();
        if (version != _historyLoadVersion)
        {
            return;
        }

        PlayerHistory = PlayerHistoryViewModel.Build(player, tournaments);
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        // Returning to the Players tab re-reads the season, since matches may have been finished
        // while the same player stayed selected.
        if (value == 0 && SelectedPlayer is not null)
        {
            _ = LoadSelectedPlayerHistoryAsync();
        }
    }

    [RelayCommand]
    public async Task LoadPlayersAsync()
    {
        var players = await _playerRepository.GetAllAsync();
        Players.Clear();
        foreach (var player in players)
        {
            Players.Add(player);
        }
        StatusMessage = $"Loaded {Players.Count} player(s).";
    }

    /// <summary>
    /// Persists a brand-new player built by the modal editor. The dialog has already validated the
    /// input, so this just applies and saves, then reselects the added row.
    /// </summary>
    public async Task CreatePlayerAsync(PlayerEditorViewModel editor)
    {
        var candidate = new Player { FirstName = string.Empty, LastName = string.Empty };
        editor.ApplyTo(candidate);
        await _playerRepository.AddAsync(candidate);
        await LoadPlayersAsync();
        SelectedPlayer = Players.FirstOrDefault(p => p.Id == candidate.Id);
        StatusMessage = $"Added {candidate.FullName}.";
    }

    /// <summary>Persists edits made in the modal editor back onto an existing player.</summary>
    public async Task UpdatePlayerAsync(Player target, PlayerEditorViewModel editor)
    {
        editor.ApplyTo(target);
        await _playerRepository.UpdateAsync(target);
        await LoadPlayersAsync();
        SelectedPlayer = Players.FirstOrDefault(p => p.Id == target.Id);
        StatusMessage = $"Saved changes to {target.FullName}.";
    }

    /// <summary>
    /// Deletes each selected player, skipping any that are still entered in a tournament (blocked
    /// by the entrant foreign key). Confirmation is handled by the caller before this runs.
    /// </summary>
    public async Task DeletePlayersAsync(IReadOnlyList<Player> players)
    {
        if (players.Count == 0)
        {
            StatusMessage = "Select one or more players to delete.";
            return;
        }

        var blocked = new List<string>();
        var deleted = 0;
        foreach (var player in players)
        {
            if (await _playerRepository.IsReferencedAsync(player.Id))
            {
                blocked.Add(player.FullName);
                continue;
            }
            await _playerRepository.DeleteAsync(player);
            deleted++;
        }

        await LoadPlayersAsync();
        StatusMessage = ComposeDeleteStatus("player", deleted, blocked);
    }

    /// <summary>
    /// Joins one roster row into another (see <see cref="IPlayerRepository.MergeAsync"/>): every
    /// tournament entry moves, blank ratings are filled, and the duplicate row is deleted unless an
    /// event already holds both. The roster and the season panel then re-read, so the joined history
    /// shows at once. The window handles the choice and the confirmation.
    /// </summary>
    public async Task MergePlayersAsync(Player keep, Player duplicate)
    {
        try
        {
            var result = await _playerRepository.MergeAsync(keep.Id, duplicate.Id);
            await LoadPlayersAsync();
            SelectedPlayer = Players.FirstOrDefault(p => p.Id == keep.Id);
            await LoadSelectedPlayerHistoryAsync();
            StatusMessage = ComposeMergeStatus(result);
        }
        catch (Exception ex)
        {
            StatusMessage = $"The merge could not be finished: {ex.Message}";
        }
    }

    private static string ComposeMergeStatus(PlayerMergeResult result)
    {
        var moved = result.EntriesMoved == 0
            ? $"No tournament entries moved to {result.KeptPlayerName}."
            : $"Moved {result.EntriesMoved} tournament {(result.EntriesMoved == 1 ? "entry" : "entries")} "
                + $"to {result.KeptPlayerName}.";

        return result.RemovedRowDeleted
            ? $"{moved} The \"{result.RemovedPlayerName}\" row is deleted."
            : $"{moved} The \"{result.RemovedPlayerName}\" row is kept: it is also entered in "
                + $"{string.Join(", ", result.TournamentsHoldingBoth.Select(name => $"\"{name}\""))}, "
                + "so that event still holds both.";
    }

    [RelayCommand]
    public async Task LoadTeamsAsync()
    {
        var teams = await _teamRepository.GetAllAsync();
        Teams.Clear();
        foreach (var team in teams)
        {
            Teams.Add(team);
        }
        StatusMessage = $"Loaded {Teams.Count} team(s).";
    }

    /// <summary>Persists a brand-new team built by the modal editor.</summary>
    public async Task CreateTeamAsync(TeamEditorViewModel editor)
    {
        var candidate = new Team { Name = string.Empty };
        editor.ApplyTo(candidate);
        await _teamRepository.AddAsync(candidate);
        await LoadTeamsAsync();
        SelectedTeam = Teams.FirstOrDefault(t => t.Id == candidate.Id);
        StatusMessage = $"Added {candidate.Name}.";
    }

    /// <summary>Persists edits made in the modal editor back onto an existing team.</summary>
    public async Task UpdateTeamAsync(Team target, TeamEditorViewModel editor)
    {
        editor.ApplyTo(target);
        await _teamRepository.UpdateAsync(target);
        await LoadTeamsAsync();
        SelectedTeam = Teams.FirstOrDefault(t => t.Id == target.Id);
        StatusMessage = $"Saved changes to {target.Name}.";
    }

    /// <summary>
    /// Deletes each selected team, skipping any that are still entered in a tournament (blocked by
    /// the entrant foreign key). Confirmation is handled by the caller before this runs.
    /// </summary>
    public async Task DeleteTeamsAsync(IReadOnlyList<Team> teams)
    {
        if (teams.Count == 0)
        {
            StatusMessage = "Select one or more teams to delete.";
            return;
        }

        var blocked = new List<string>();
        var deleted = 0;
        foreach (var team in teams)
        {
            if (await _teamRepository.IsReferencedAsync(team.Id))
            {
                blocked.Add(team.Name);
                continue;
            }
            await _teamRepository.DeleteAsync(team);
            deleted++;
        }

        await LoadTeamsAsync();
        StatusMessage = ComposeDeleteStatus("team", deleted, blocked);
    }

    private static string ComposeDeleteStatus(string noun, int deleted, List<string> blocked)
    {
        var parts = new List<string>();
        if (deleted > 0)
        {
            parts.Add($"Deleted {deleted} {noun}(s).");
        }
        if (blocked.Count > 0)
        {
            parts.Add($"Could not delete {string.Join(", ", blocked)} - still entered in a tournament.");
        }
        return parts.Count > 0 ? string.Join(" ", parts) : $"No {noun}s were deleted.";
    }
}
