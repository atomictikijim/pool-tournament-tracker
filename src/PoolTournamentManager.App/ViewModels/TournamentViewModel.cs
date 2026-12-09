using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Interfaces;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

public partial class TournamentViewModel : ObservableObject
{
    private readonly ITournamentRepository _tournamentRepository;
    private readonly IPlayerRepository _playerRepository;
    private readonly ITeamRepository _teamRepository;
    private readonly BracketGenerationService _bracketService;
    private readonly RoundRobinSchedulingService _roundRobinService;
    private readonly RingGameService _ringGameService;
    private readonly ChipGameService _chipGameService;
    private readonly IUserConfirmation _userConfirmation;

    /// <summary>The live round, its countdown and the sudden-death flags, shared with the Display
    /// window so both screens count down the same round on the same clock (see LiveRoundMonitor).</summary>
    public LiveRoundMonitor Live { get; }

    public TournamentStateService State { get; }

    public ObservableCollection<PlayerSelectionItem> EntrantCandidates { get; } = new();

    public ObservableCollection<TeamSelectionItem> TeamCandidates { get; } = new();

    /// <summary>Sentinel item meaning "don't filter by this field" in the Division/Location
    /// filter drop-downs.</summary>
    public const string AllFilterOption = "(All)";

    // Options for the Tournament tab's status filter. A bracket/round-robin tournament sits at
    // NotStarted until its first match is actually started (see StartMatchAsync), then InProgress
    // until it finishes - Ring Game/Chip Tournament skip straight to InProgress on creation, since
    // they have no separate "not started" bracket/schedule phase.
    public const string StatusFilterAll = "All";
    public const string StatusFilterNotStarted = "Not Started";
    public const string StatusFilterInProgress = "In Progress";
    public const string StatusFilterCompleted = "Completed";

    /// <summary>Shows only archived tournaments. Unlike the other choices it is a flag rather than a
    /// status: an archived tournament keeps the status it finished with, and "All" deliberately
    /// leaves archived rows out - putting an event away is the point of archiving it.</summary>
    public const string StatusFilterArchived = "Archived";

    /// <summary>Choices for the tournament-list status filter on the Tournament tab.</summary>
    public ObservableCollection<string> AvailableStatusFilters { get; } =
        new() { StatusFilterAll, StatusFilterNotStarted, StatusFilterInProgress, StatusFilterCompleted, StatusFilterArchived };

    /// <summary>Distinct Division values currently in TeamCandidates, for the Division filter
    /// drop-down, plus the leading "(All)" option.</summary>
    public ObservableCollection<string> AvailableDivisionFilters { get; } = new() { AllFilterOption };

    /// <summary>Distinct Location values currently in TeamCandidates, for the Location filter
    /// drop-down, plus the leading "(All)" option.</summary>
    public ObservableCollection<string> AvailableLocationFilters { get; } = new() { AllFilterOption };

    private ICollectionView? _entrantCandidatesView;
    private ICollectionView? _teamCandidatesView;
    private ICollectionView? _tournamentsView;

    /// <summary>Filters the Tournament tab's list by status ("All" / "In Progress" / "Completed").</summary>
    [ObservableProperty]
    private string _tournamentStatusFilter = StatusFilterAll;

    /// <summary>The live filtered view of <see cref="EntrantCandidates"/> - the same view WPF's
    /// default binding uses, exposed so filter behavior can be verified without a running UI.</summary>
    public ICollectionView EntrantCandidatesView => _entrantCandidatesView!;

    /// <summary>The live filtered view of <see cref="TeamCandidates"/> - see <see cref="EntrantCandidatesView"/>.</summary>
    public ICollectionView TeamCandidatesView => _teamCandidatesView!;

    /// <summary>The live status-filtered view of the tournament list - see <see cref="EntrantCandidatesView"/>.</summary>
    public ICollectionView TournamentsView => _tournamentsView!;

    /// <summary>Filters the Entrants checklist by player name (substring, case-insensitive).</summary>
    [ObservableProperty]
    private string? _entrantNameFilter;

    /// <summary>Filters the Entrants checklist to players whose current rating (see
    /// <see cref="NewTournamentRatingSystem"/>) is at least this value. Players with no rating in
    /// that system are hidden while a min/max filter is active.</summary>
    [ObservableProperty]
    private int? _entrantMinRating;

    [ObservableProperty]
    private int? _entrantMaxRating;

    /// <summary>Filters the Teams checklist by team name (substring, case-insensitive).</summary>
    [ObservableProperty]
    private string? _teamNameFilter;

    [ObservableProperty]
    private string _teamDivisionFilter = AllFilterOption;

    [ObservableProperty]
    private string _teamLocationFilter = AllFilterOption;

    /// <summary>"Fargo rating" / "APA 8-Ball rating" etc., for the min/max filter's label.</summary>
    public string EntrantRatingFilterLabel => $"{SeedingService.GetRatingLabel(NewTournamentRatingSystem)} rating";

    /// <summary>Roster players not already entered in the active tournament, for the "Add Player" picker.</summary>
    public ObservableCollection<Player> AddablePlayers { get; } = new();

    /// <summary>Roster teams not already entered in the active tournament, for the "Add Team" picker.</summary>
    public ObservableCollection<Team> AddableTeams { get; } = new();

    /// <summary>
    /// The active tournament's field, one row per entrant: the entry fee collected from them and whether
    /// they are still in it. Rebuilt when the field changes rather than on every match, so a tick in the
    /// Paid column is never pulled out from under the checkbox that is committing it (the v0.66 trap).
    /// </summary>
    public ObservableCollection<EntrantRosterRowViewModel> Entrants { get; } = new();

    /// <summary>True while there is a field to show - any format that takes an entry fee, once it has
    /// entrants. Ring Game is left out: its money is its own buy-in ledger, not an entry fee.</summary>
    public bool HasEntrantRoster => Entrants.Count > 0;

    /// <summary>"$360 of $400 collected · 2 unpaid · 1 withdrawn" for the roster's header.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EntrantRosterHeader))]
    private string _entrantRosterSummary = string.Empty;

    public string EntrantRosterHeader => $"Entries & entry fees — {EntrantRosterSummary}";

    /// <summary>The pending save for a Paid tick, so a test can wait for the write the same way
    /// <see cref="TournamentStateService.TableAssignmentSave"/> lets it wait for a table pick.</summary>
    public Task EntryFeeSave { get; private set; } = Task.CompletedTask;

    [ObservableProperty]
    private Player? _selectedPlayerToAdd;

    [ObservableProperty]
    private Team? _selectedTeamToAdd;

    /// <summary>
    /// True while the active tournament hasn't had any match/game actually played yet, so a new
    /// entrant can be added and the bracket/schedule safely regenerated from scratch. An
    /// auto-completed first-round bye does not count as "played" (see ComputeCanAddEntrant).
    /// </summary>
    public bool CanAddEntrant { get; private set; }

    /// <summary>True while the active tournament is still NotStarted and is a format with a
    /// seeded bracket/schedule (not Ring Game/Chip Tournament) - gates the "Reshuffle Bracket"
    /// button, since once a match starts the field is locked in for good.</summary>
    public bool CanReshuffleBracket { get; private set; }

    /// <summary>Fired after a tournament is created or its settings are saved, so the app can
    /// switch to the Tournament tab and show it - see MainWindowViewModel.</summary>
    public event Action? TournamentReady;

    /// <summary>The tournament currently being edited via "Edit Tournament" (null while the form
    /// is in plain create mode) - see BeginEditTournament/SaveTournamentSettingsAsync.</summary>
    private Tournament? _editingTournament;

    /// <summary>True while the Tournament Settings form is editing an existing tournament rather
    /// than building a new one - swaps "Create Tournament" for "Save Settings".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCreatingNewTournament))]
    [NotifyPropertyChangedFor(nameof(FormHeaderText))]
    private bool _isEditingExistingTournament;

    public bool IsCreatingNewTournament => !IsEditingExistingTournament;

    public string FormHeaderText => IsEditingExistingTournament ? "Edit Tournament" : "Create Tournament";

    /// <summary>True while a tournament is loaded on the board - gates the Export button and the
    /// event-date field, since both act on the tournament the director is looking at.</summary>
    public bool CanExportTournament => State.ActiveTournament is not null;

    /// <summary>True while a tournament is loaded on the board. Named for its own use here: the
    /// event date can be corrected at any status, unlike the settings form.</summary>
    public bool HasActiveTournament => State.ActiveTournament is not null;

    /// <summary>True while the tournament selected in the Tournament tab's list is NotStarted and
    /// not archived, so its settings can still be safely edited/rebuilt - gates the "Edit Tournament"
    /// button. An archived event is out of the working list; restore it first.</summary>
    public bool CanEditSelectedTournament => SelectedTournamentSummary is { IsArchived: false, Status: TournamentStatus.NotStarted };

    /// <summary>
    /// True when the selected tournament's money can be changed - at any status, because an entry fee,
    /// the host's cut and the paid places are often corrected while the event runs or after it has
    /// finished. Not while it is archived or locked, and only for the formats that charge a fee. This
    /// path writes the money alone (see <see cref="SaveMoneySettingsAsync"/>), so the field, the
    /// tables and every result stay exactly as they are.
    /// </summary>
    public bool CanEditTournamentMoney => SelectedTournamentSummary is { IsArchived: false, IsLocked: false } selected
        && FormatHasEntryFee(selected.Format);

    /// <summary>Ring Game keeps its money in its own buy-in ledger and Modified Single Elimination is a
    /// no-prize qualifier, so neither has an entry fee and paid places to edit.</summary>
    public static bool FormatHasEntryFee(TournamentFormat format) =>
        format is not (TournamentFormat.RingGame or TournamentFormat.ModifiedSingleElimination);

    /// <summary>Gates the Archive button: something is selected and it isn't already put away.</summary>
    public bool CanArchiveSelectedTournament => SelectedTournamentSummary is { IsArchived: false };

    /// <summary>Gates the Restore button - only an archived selection can be brought back.</summary>
    public bool CanRestoreSelectedTournament => SelectedTournamentSummary is { IsArchived: true };

    /// <summary>True while the tournament on the board is locked: results and records are read-only
    /// until it is explicitly unlocked.</summary>
    public bool IsActiveTournamentLocked => State.ActiveTournament?.IsLocked ?? false;

    /// <summary>Gates the Lock button: only a finished, unlocked tournament can be locked.</summary>
    public bool CanLockActiveTournament => State.ActiveTournament is { IsLocked: false, Status: TournamentStatus.Completed };

    /// <summary>Gates the Unlock button.</summary>
    public bool CanUnlockActiveTournament => State.ActiveTournament is { IsLocked: true };

    /// <summary>True while nothing about the board's tournament may be written - the inverse of the
    /// lock, bound to the date box, Add Table and the roster's Paid boxes.</summary>
    public bool CanChangeActiveTournament => State.ActiveTournament is { IsLocked: false };

    public IEnumerable<GameType> GameTypes { get; } = Enum.GetValues<GameType>();
    public IEnumerable<TournamentFormat> Formats { get; } = Enum.GetValues<TournamentFormat>();
    public IEnumerable<RatingSystem> RatingSystems { get; } = Enum.GetValues<RatingSystem>();
    public IEnumerable<RingGameType> RingGameTypes { get; } = Enum.GetValues<RingGameType>();

    [ObservableProperty]
    private Tournament? _selectedTournamentSummary;

    [ObservableProperty]
    private string _newTournamentName = string.Empty;

    /// <summary>
    /// The day the event is played, as typed in the user's own date format. Exports print it, since
    /// the creation date (often a week earlier, when the tournament was set up) would be the wrong
    /// date on a sheet handed out at the event. Empty means not recorded.
    /// </summary>
    [ObservableProperty]
    private string _newTournamentEventDateText = DateTime.Today.ToString("d", CultureInfo.CurrentCulture);

    /// <summary>
    /// The event date as typed for the tournament currently on the board. Separate from
    /// <see cref="NewTournamentEventDateText"/> on purpose: the settings form's save clears and
    /// rebuilds a tournament's entire content, which is exactly what must not happen to a bracket
    /// that is already being played or has finished - and until this existed, a running or completed
    /// event's date could not be set at all.
    /// </summary>
    [ObservableProperty]
    private string _activeTournamentEventDateText = string.Empty;

    [ObservableProperty]
    private GameType _newTournamentGameType = GameType.EightBall;

    [ObservableProperty]
    private TournamentFormat _newTournamentFormat = TournamentFormat.SingleElimination;

    [ObservableProperty]
    private RatingSystem _newTournamentRatingSystem = RatingSystem.Fargo;

    /// <summary>Number of tables to create up front. Required for every format except Ring Game.</summary>
    [ObservableProperty]
    private int _newTournamentTableCount = 4;

    /// <summary>Whether the tournament being created uses Team entrants instead of individual Players.
    /// Only offered for Single/Double Elimination - see <see cref="IsTeamEligibleFormat"/>.</summary>
    [ObservableProperty]
    private bool _useTeams;

    [ObservableProperty]
    private RingGameType _newRingGameType = RingGameType.NineBall;

    [ObservableProperty]
    private decimal _newRingBuyIn = 20m;

    [ObservableProperty]
    private decimal _newRingFivePayout = 5m;

    [ObservableProperty]
    private decimal _newRingNinePayout = 10m;

    [ObservableProperty]
    private int _newChipStartingChips = 3;

    /// <summary>When true, a Chip Tournament assigns starting chips by skill range
    /// (<see cref="NewChipRatingSystem"/> + <see cref="NewChipRanges"/>) instead of the flat
    /// <see cref="NewChipStartingChips"/>, which then becomes the fallback for unrated players.</summary>
    [ObservableProperty]
    private bool _newChipUsesSkillRanges;

    /// <summary>Which rating drives the chip skill ranges (when <see cref="NewChipUsesSkillRanges"/>).</summary>
    [ObservableProperty]
    private RatingSystem _newChipRatingSystem = RatingSystem.Fargo;

    /// <summary>The editable "skill range → chips" rows shown when <see cref="NewChipUsesSkillRanges"/>.</summary>
    public ObservableCollection<ChipRangeInputViewModel> NewChipRanges { get; } = new();

    /// <summary>Seed a sensible starter set of ranges the first time skill-based chips are turned on
    /// (the operator edits them from there), so the grid is never empty and confusing.</summary>
    partial void OnNewChipUsesSkillRangesChanged(bool value)
    {
        if (value && NewChipRanges.Count == 0)
        {
            NewChipRanges.Add(new ChipRangeInputViewModel { MinRating = 650, MaxRating = null, Chips = 3 });
            NewChipRanges.Add(new ChipRangeInputViewModel { MinRating = 550, MaxRating = 649, Chips = 4 });
            NewChipRanges.Add(new ChipRangeInputViewModel { MinRating = 450, MaxRating = 549, Chips = 5 });
            NewChipRanges.Add(new ChipRangeInputViewModel { MinRating = null, MaxRating = 449, Chips = 6 });
        }
    }

    [RelayCommand]
    private void AddChipRange() => NewChipRanges.Add(new ChipRangeInputViewModel());

    [RelayCommand]
    private void RemoveChipRange(ChipRangeInputViewModel? row)
    {
        if (row is not null)
        {
            NewChipRanges.Remove(row);
        }
    }

    /// <summary>Per-entrant entry fee. Shown for every format except Ring Game, which has its
    /// own separate buy-in - see <see cref="ShowEntryFeeSection"/>.</summary>
    [ObservableProperty]
    private decimal _newEntryFee;

    /// <summary>Percentage of total entry fees the tournament host keeps.</summary>
    [ObservableProperty]
    private decimal _newHostFeePercentage;

    /// <summary>Number of finishing places that receive a prize-pool payout. 0 = no payouts
    /// configured. Resizes <see cref="NewPrizePlaceInputs"/> when changed.</summary>
    [ObservableProperty]
    private int _newPayoutPlaceCount;

    /// <summary>One "Place N: __ %" row per configured payout place.</summary>
    public ObservableCollection<PrizePlaceInputViewModel> NewPrizePlaceInputs { get; } = new();

    /// <summary>
    /// Official start time per round of the APA team format, one row per printed stage. Only
    /// Modified Single Elimination is scheduled by round; every other format is match-driven and
    /// so has no round-level start to publish.
    /// </summary>
    public ObservableCollection<RoundScheduleRowViewModel> NewRoundScheduleRows { get; } = new();

    /// <summary>The normal time limit for a round, as typed - saved by RoundScheduleService's
    /// sudden-death rule. Empty turns sudden death off; the APA's game defaults are prefilled.</summary>
    [ObservableProperty]
    private string _suddenDeathLimitText = string.Empty;

    public bool ShowRoundSchedule => NewTournamentFormat == TournamentFormat.ModifiedSingleElimination;

    /// <summary>The APA's sudden-death rule for the game being configured, shown beside the timing
    /// fields so the director knows what the deadline means for the game they picked.</summary>
    public string RoundScheduleGuideline => RoundScheduleService.ApaGuideline(NewTournamentGameType);

    [ObservableProperty]
    private string? _statusMessage;

    /// <summary>True while the create form has Ring Game selected, so ring-only fields can show.</summary>
    public bool IsCreatingRingGame => NewTournamentFormat == TournamentFormat.RingGame;

    /// <summary>True while the create form has Chip Tournament selected, so chip-only fields can show.</summary>
    public bool IsCreatingChipTournament => NewTournamentFormat == TournamentFormat.ChipTournament;

    /// <summary>Every format except Ring Game requires a table count before creating.</summary>
    public bool RequiresTableCount => NewTournamentFormat != TournamentFormat.RingGame;

    /// <summary>Only Single/Double/Modified Single Elimination can be run with Team entrants.</summary>
    public bool IsTeamEligibleFormat => NewTournamentFormat is TournamentFormat.SingleElimination
        or TournamentFormat.DoubleElimination or TournamentFormat.ModifiedSingleElimination;

    /// <summary>True while the create form should show the Player checklist/rating controls
    /// instead of the Team checklist (i.e. UseTeams is off).</summary>
    public bool ShowPlayerEntrants => !UseTeams;

    /// <summary>Modified Single Elimination draws round 1 at random - the "seed by rating"
    /// control doesn't apply and is hidden for this format.</summary>
    public bool UsesRandomDraw => NewTournamentFormat == TournamentFormat.ModifiedSingleElimination;

    /// <summary>True while the "seed by rating" control should show: only the formats that
    /// actually seed a bracket/schedule. Modified Single Elimination always draws at random, and
    /// Ring Game / Chip Tournament don't seed at all (a Chip Tournament assigns starting chips by
    /// rating instead), so offering a seeding system there would do nothing. See FUNCTIONS.md.</summary>
    public bool ShowSeedByRating => ShowPlayerEntrants && !UsesRandomDraw
        && NewTournamentFormat is TournamentFormat.SingleElimination
            or TournamentFormat.DoubleElimination
            or TournamentFormat.RoundRobin;

    /// <summary>True for the formats that can pay a prize pool. Ring Game has its own separate
    /// buy-in/money-ball model with no discrete finishing order, and Modified Single Elimination is
    /// a no-prize qualifier - both are excluded in PrizePayoutService too.</summary>
    public bool ShowEntryFeeSection => NewTournamentFormat is not (TournamentFormat.RingGame
        or TournamentFormat.ModifiedSingleElimination);

    /// <summary>Live "money that has come in" preview: entry fee times the currently-selected
    /// entrant count (Players or Teams, whichever checklist is active).</summary>
    public string TotalEntryFeesDisplay
    {
        get
        {
            var count = UseTeams
                ? TeamCandidates.Count(c => c.IsSelected)
                : EntrantCandidates.Count(c => c.IsSelected);
            return (NewEntryFee * count).ToString("C0");
        }
    }

    /// <summary>Live sum of the configured prize-place percentages, for the "Total: XX%" hint.</summary>
    public decimal PrizePlacePercentageTotal => NewPrizePlaceInputs.Sum(p => p.Percentage);

    /// <summary>True when no payout places are configured, or their percentages sum to 100.</summary>
    public bool IsPrizePlacePercentageValid =>
        NewPayoutPlaceCount == 0 || Math.Abs(PrizePlacePercentageTotal - 100m) < 0.01m;

    partial void OnNewTournamentFormatChanged(TournamentFormat value)
    {
        OnPropertyChanged(nameof(ShowRoundSchedule));

        // Picking the APA team format must not leave sudden death silently off for the default
        // 8-Ball tournament: prefill the published limit before the rows are built, so they carry
        // the sudden-death time straight away (a custom limit is kept).
        SuddenDeathLimitText = RoundScheduleService.PrefillSuddenDeathText(SuddenDeathLimitText, NewTournamentGameType) ?? string.Empty;
        RebuildRoundScheduleForm();
        OnPropertyChanged(nameof(IsCreatingRingGame));
        OnPropertyChanged(nameof(IsCreatingChipTournament));
        OnPropertyChanged(nameof(RequiresTableCount));
        OnPropertyChanged(nameof(IsTeamEligibleFormat));
        OnPropertyChanged(nameof(UsesRandomDraw));
        OnPropertyChanged(nameof(ShowSeedByRating));
        OnPropertyChanged(nameof(ShowEntryFeeSection));
        if (!IsTeamEligibleFormat)
        {
            UseTeams = false;
        }
        RefreshEntrantCandidateRatings();
    }

    /// <summary>Prefills the APA's published sudden-death limit for the game when the director leaves
    /// the limit blank (8-Ball 3 h 45 m, 9-Ball 3 h), and refreshes the rule hint, so a new modified
    /// tournament starts from the APA schedule while any limit the director typed is left alone.</summary>
    partial void OnNewTournamentGameTypeChanged(GameType value)
    {
        OnPropertyChanged(nameof(RoundScheduleGuideline));
        SuddenDeathLimitText = RoundScheduleService.PrefillSuddenDeathText(SuddenDeathLimitText, value) ?? string.Empty;
    }

    partial void OnSuddenDeathLimitTextChanged(string value) => ApplySuddenDeathLimit();

    /// <summary>Rebuilds the round-schedule rows for the currently-selected format: the six printed
    /// stages of Modified Single Elimination, or none for a match-driven format.</summary>
    private void RebuildRoundScheduleForm()
    {
        NewRoundScheduleRows.Clear();
        foreach (var stage in RoundScheduleService.StagesFor(NewTournamentFormat))
        {
            NewRoundScheduleRows.Add(new RoundScheduleRowViewModel(stage));
        }

        ApplySuddenDeathLimit();
    }

    /// <summary>Pushes the typed normal time limit onto every row so each row's sudden-death preview
    /// refreshes while the director edits the schedule.</summary>
    private void ApplySuddenDeathLimit()
    {
        var minutes = int.TryParse(SuddenDeathLimitText, out var value) && value > 0 ? value : (int?)null;
        foreach (var row in NewRoundScheduleRows)
        {
            row.SuddenDeathMinutes = minutes;
        }
    }

    partial void OnUseTeamsChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowPlayerEntrants));
        OnPropertyChanged(nameof(ShowSeedByRating));
        OnPropertyChanged(nameof(TotalEntryFeesDisplay));
        RefreshEntrantCandidateRatings();
    }

    partial void OnNewTournamentRatingSystemChanged(RatingSystem value)
    {
        RefreshEntrantCandidateRatings();
        OnPropertyChanged(nameof(EntrantRatingFilterLabel));
        _entrantCandidatesView?.Refresh();
    }

    /// <summary>Pushes the currently-selected "Seed by rating" system (or null while that control
    /// is hidden/inapplicable) onto every entrant candidate, so the checklist label shows the
    /// matching rating - see PlayerSelectionItem.DisplayLabel.</summary>
    private void RefreshEntrantCandidateRatings()
    {
        var ratingSystem = ShowSeedByRating ? NewTournamentRatingSystem : (RatingSystem?)null;
        foreach (var candidate in EntrantCandidates)
        {
            candidate.RatingSystem = ratingSystem;
        }
    }

    partial void OnNewEntryFeeChanged(decimal value) => OnPropertyChanged(nameof(TotalEntryFeesDisplay));

    partial void OnNewPayoutPlaceCountChanged(int value)
    {
        var target = Math.Max(0, value);
        while (NewPrizePlaceInputs.Count < target)
        {
            var row = new PrizePlaceInputViewModel(NewPrizePlaceInputs.Count + 1);
            row.PropertyChanged += OnPrizePlaceInputChanged;
            NewPrizePlaceInputs.Add(row);
        }
        while (NewPrizePlaceInputs.Count > target)
        {
            var last = NewPrizePlaceInputs[^1];
            last.PropertyChanged -= OnPrizePlaceInputChanged;
            NewPrizePlaceInputs.RemoveAt(NewPrizePlaceInputs.Count - 1);
        }

        OnPropertyChanged(nameof(PrizePlacePercentageTotal));
        OnPropertyChanged(nameof(IsPrizePlacePercentageValid));
    }

    private void OnPrizePlaceInputChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PrizePlaceInputViewModel.Percentage))
        {
            OnPropertyChanged(nameof(PrizePlacePercentageTotal));
            OnPropertyChanged(nameof(IsPrizePlacePercentageValid));
        }
    }

    public TournamentViewModel(
        ITournamentRepository tournamentRepository,
        IPlayerRepository playerRepository,
        ITeamRepository teamRepository,
        BracketGenerationService bracketService,
        RoundRobinSchedulingService roundRobinService,
        RingGameService ringGameService,
        ChipGameService chipGameService,
        TournamentStateService state,
        IUserConfirmation? userConfirmation = null,
        Func<DateTime>? now = null)
    {
        _tournamentRepository = tournamentRepository;
        _playerRepository = playerRepository;
        _teamRepository = teamRepository;
        _bracketService = bracketService;
        _roundRobinService = roundRobinService;
        _ringGameService = ringGameService;
        _chipGameService = chipGameService;
        _userConfirmation = userConfirmation ?? AcceptingUserConfirmation.Instance;
        Live = new LiveRoundMonitor(now ?? (() => DateTime.Now));
        Live.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        State = state;
        State.PropertyChanged += OnStateChanged;
        RebuildBracket();

        _entrantCandidatesView = CollectionViewSource.GetDefaultView(EntrantCandidates);
        _entrantCandidatesView.Filter = FilterEntrantCandidate;
        _teamCandidatesView = CollectionViewSource.GetDefaultView(TeamCandidates);
        _teamCandidatesView.Filter = FilterTeamCandidate;

        // The Tournament tab's ListBox binds State.Tournaments; filtering its default view (the same
        // view the ListBox uses) hides rows by status without touching the underlying collection, so
        // a reload (Clear/Add in LoadTournamentsAsync) re-applies the filter automatically.
        _tournamentsView = CollectionViewSource.GetDefaultView(State.Tournaments);
        _tournamentsView.Filter = FilterTournament;
    }

    /// <summary>Starts the countdown ticking. Called when the main window opens, so a view model
    /// built (and thrown away) without a window - a test, or the DI container's temporary instance -
    /// never leaves a timer running.</summary>
    public void StartLiveRoundClock() => Live.Start();

    /// <summary>Stops the countdown when the main window closes.</summary>
    public void StopLiveRoundClock() => Live.Stop();

    private bool FilterTournament(object obj)
    {
        if (obj is not Tournament tournament)
        {
            return true;
        }

        // Archived is its own view of the list: it hides a tournament from every other choice
        // (including All), and the Archived choice shows nothing else. That is what makes
        // "archive" take an event out of the way without deleting a single result.
        if (tournament.IsArchived)
        {
            return TournamentStatusFilter == StatusFilterArchived;
        }

        return TournamentStatusFilter switch
        {
            StatusFilterNotStarted => tournament.Status == TournamentStatus.NotStarted,
            StatusFilterInProgress => tournament.Status == TournamentStatus.InProgress,
            StatusFilterCompleted => tournament.Status == TournamentStatus.Completed,
            StatusFilterArchived => false,
            _ => true,
        };
    }

    partial void OnTournamentStatusFilterChanged(string value) => _tournamentsView?.Refresh();

    private bool FilterEntrantCandidate(object obj)
    {
        if (obj is not PlayerSelectionItem item)
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(EntrantNameFilter) &&
            !item.Player.FullName.Contains(EntrantNameFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (EntrantMinRating is not null || EntrantMaxRating is not null)
        {
            var rating = SeedingService.GetRatingValue(item.Player, NewTournamentRatingSystem);
            if (rating is null)
            {
                return false;
            }
            if (EntrantMinRating is not null && rating < EntrantMinRating)
            {
                return false;
            }
            if (EntrantMaxRating is not null && rating > EntrantMaxRating)
            {
                return false;
            }
        }

        return true;
    }

    private bool FilterTeamCandidate(object obj)
    {
        if (obj is not TeamSelectionItem item)
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(TeamNameFilter) &&
            !item.Team.Name.Contains(TeamNameFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (TeamDivisionFilter != AllFilterOption &&
            !string.Equals(item.Team.Division, TeamDivisionFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (TeamLocationFilter != AllFilterOption &&
            !string.Equals(item.Team.Location, TeamLocationFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    partial void OnEntrantNameFilterChanged(string? value) => _entrantCandidatesView?.Refresh();
    partial void OnEntrantMinRatingChanged(int? value) => _entrantCandidatesView?.Refresh();
    partial void OnEntrantMaxRatingChanged(int? value) => _entrantCandidatesView?.Refresh();
    partial void OnTeamNameFilterChanged(string? value) => _teamCandidatesView?.Refresh();
    partial void OnTeamDivisionFilterChanged(string value) => _teamCandidatesView?.Refresh();
    partial void OnTeamLocationFilterChanged(string value) => _teamCandidatesView?.Refresh();

    // ---- Live bracket tree (editable) --------------------------------------------------------
    // Same tree layout as the read-only Display window, but with taller boxes so each match can
    // carry inline score inputs + a Report control. Rebuilt whenever the shared round data changes.
    private const double EditableBoxWidth = 250;
    private const double EditableBoxHeight = 108;

    // Modified Single Elimination's boxes also carry the "Loser to ..." helper line under the
    // action row (see MatchRowViewModel.LoserToLabel), so they need the extra height.
    private const double EditableBoxHeightWithLoserLine = 126;
    private const double EditableRowGap = 18;

    private const double MinBracketZoom = 0.15;
    private const double MaxBracketZoom = 2.0;
    private const double BracketZoomStep = 0.1;

    /// <summary>Scale factor applied to the bracket tree via a LayoutTransform - lets the operator
    /// zoom in for readability or out to see the whole tree at once. 1.0 = actual size.</summary>
    [ObservableProperty]
    private double _bracketZoom = 1.0;

    /// <summary>"100%"-style text for the zoom control's readout.</summary>
    public string BracketZoomDisplay => BracketZoom.ToString("P0");

    partial void OnBracketZoomChanged(double value) => OnPropertyChanged(nameof(BracketZoomDisplay));

    [RelayCommand]
    private void ZoomBracketIn() => BracketZoom = Math.Min(MaxBracketZoom, Math.Round(BracketZoom + BracketZoomStep, 2));

    [RelayCommand]
    private void ZoomBracketOut() => BracketZoom = Math.Max(MinBracketZoom, Math.Round(BracketZoom - BracketZoomStep, 2));

    [RelayCommand]
    private void ResetBracketZoom() => BracketZoom = 1.0;

    /// <summary>Sets the zoom to whatever scale fits the bracket's full extent into the given
    /// viewport (clamped to the same range the +/- buttons respect). The viewport size is only
    /// known to the view (a ScrollViewer's measured size), so the "Fit" button's code-behind
    /// click handler computes it and calls this rather than a bare property setter.</summary>
    public void FitBracketToViewport(double viewportWidth, double viewportHeight)
        => FitToViewport(Bracket.Width, Bracket.Height, viewportWidth, viewportHeight);

    /// <summary>Sets the zoom so content of the given (unscaled) size fits into the given viewport,
    /// clamped to the same range the +/- buttons respect. Shared by the elimination bracket (via
    /// <see cref="FitBracketToViewport"/>) and the round-robin round columns, whose content size the
    /// view measures off the rendered element rather than a precomputed layout - the same split the
    /// Display window uses, so both windows behave alike.</summary>
    public void FitToViewport(double contentWidth, double contentHeight, double viewportWidth, double viewportHeight)
    {
        if (contentWidth <= 0 || contentHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        var scale = Math.Min(viewportWidth / contentWidth, viewportHeight / contentHeight);
        BracketZoom = Math.Clamp(Math.Round(scale, 2), MinBracketZoom, MaxBracketZoom);
    }

    /// <summary>The positioned bracket tree for elimination formats (empty otherwise).</summary>
    public BracketLayout Bracket { get; private set; } = new();

    /// <summary>True when the active tournament is a single/double-elimination bracket.</summary>
    public bool IsEliminationBracket { get; private set; }

    /// <summary>True for round-robin, which falls back to the simple round-column list.</summary>
    public bool ShowFlatRounds { get; private set; }

    /// <summary>The zoom controls apply to both scaled views - the elimination bracket and the
    /// round-robin round columns (both scale via a LayoutTransform bound to <see cref="BracketZoom"/>)
    /// - and hide for the ring/chip boards, which have no scaled canvas. Mirrors
    /// DisplayWindowViewModel.ShowZoomControls so the two windows show the same control set.</summary>
    public bool ShowZoomControls => IsEliminationBracket || ShowFlatRounds;

    /// <summary>
    /// True while the board shows only the matches still to play - the ones on a table now and the ones
    /// not started yet - with every finished match hidden. The remaining boxes keep the places they
    /// hold on the full bracket, so the to-play view is still the same board with the played part taken
    /// out. Mirrors DisplayWindowViewModel.HideCompletedMatches so both windows offer the same view.
    /// </summary>
    [ObservableProperty]
    private bool _hideCompletedMatches;

    partial void OnHideCompletedMatchesChanged(bool value) => RebuildBracket();

    /// <summary>
    /// The band views this board offers: a two-band (double-elimination) board can be read as the whole
    /// bracket, its winners side or its losers side; a one-band board only as the whole thing.
    /// </summary>
    public IReadOnlyList<BracketViewOption> BracketViewOptions { get; private set; } = BracketViewOption.SingleBand;

    /// <summary>True when there is a band to choose between - the picker is hidden otherwise.</summary>
    public bool ShowBracketViewPicker => BracketViewOptions.Count > 1;

    private BracketViewOption? _selectedBracketView = BracketViewOption.SingleBand[0];

    /// <summary>
    /// Which part of the board is on screen. Mirrors DisplayWindowViewModel.SelectedBracketView.
    /// </summary>
    public BracketViewOption? SelectedBracketView
    {
        get => _selectedBracketView;
        set
        {
            if (SetProperty(ref _selectedBracketView, value))
            {
                RebuildBracket();
            }
        }
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TournamentStateService.ActiveTournament)
            or nameof(TournamentStateService.Rounds))
        {
            RebuildBracket();
        }

        // A pick only moves a table between unfinished matches, so the sheet keeps its rows (and any
        // picker still committing) and just re-reads the table strip and its "n tables free" line.
        if (e.PropertyName == nameof(TournamentStateService.Tables)
            && RoundSheet is not null
            && State.ActiveTournament is { } active)
        {
            RoundSheet.UpdateTables(active);
        }

        // A table picked on a box saves itself (see TournamentStateService.OnRowTablePicked); the
        // board keeps showing the pick either way, so the status line is the director's only sign
        // that the write did not land.
        if (e.PropertyName == nameof(TournamentStateService.TableAssignmentError)
            && State.TableAssignmentError.Length > 0)
        {
            StatusMessage = State.TableAssignmentError;
        }
    }

    private Guid? _tracedNodeId;

    /// <summary>
    /// Traces one match's path on the operator's board - the matches that fed it, the winner's
    /// progression and the loser's drop - and dims everything else; the same match again clears it,
    /// and a null node (a click on empty canvas) clears it too. The Display window does the same, on
    /// its own copy of the board.
    /// </summary>
    public void SelectMatch(Guid? nodeId)
    {
        _tracedNodeId = nodeId is not null && nodeId == _tracedNodeId ? null : nodeId;
        Bracket.Trace(_tracedNodeId);
        _tracedNodeId = Bracket.TracedNodeId;
    }

    private void RebuildBracket()
    {
        var format = State.ActiveTournament?.Format;
        IsEliminationBracket = format is TournamentFormat.SingleElimination or TournamentFormat.DoubleElimination
            or TournamentFormat.ModifiedSingleElimination;
        ShowFlatRounds = format is TournamentFormat.RoundRobin;
        Bracket = IsEliminationBracket
            ? BracketLayoutBuilder.Build(
                State.Rounds,
                EditableBoxWidth,
                State.ActiveTournament?.Format == TournamentFormat.ModifiedSingleElimination
                    ? EditableBoxHeightWithLoserLine
                    : EditableBoxHeight,
                EditableRowGap)
            : new BracketLayout();

        BracketViewOptions = State.Rounds.Any(r => r.Side == BracketSide.Losers)
            ? BracketViewOption.TwoBands
            : BracketViewOption.SingleBand;

        // A band that no longer exists - a double-elimination board swapped for a single-elimination
        // one - falls back to the whole bracket. Set through the field so it doesn't rebuild twice.
        if (SelectedBracketView is null || !BracketViewOptions.Contains(SelectedBracketView))
        {
            _selectedBracketView = BracketViewOptions[0];
            OnPropertyChanged(nameof(SelectedBracketView));
        }

        if (SelectedBracketView?.View is { } view)
        {
            Bracket.ShowSide(view);
        }

        if (HideCompletedMatches)
        {
            Bracket.HideCompleted();
        }

        // A rebuild carries no trace of the old board, so put back whichever match was being traced -
        // Trace drops it by itself if that match is no longer there.
        Bracket.Trace(_tracedNodeId);
        _tracedNodeId = Bracket.TracedNodeId;

        OnPropertyChanged(nameof(Bracket));
        OnPropertyChanged(nameof(IsEliminationBracket));
        OnPropertyChanged(nameof(ShowFlatRounds));
        OnPropertyChanged(nameof(ShowZoomControls));
        OnPropertyChanged(nameof(BracketViewOptions));
        OnPropertyChanged(nameof(ShowBracketViewPicker));

        // The live round is a property of the rebuilt board - which stage it has reached is read off
        // the matches - so it is worked out here, once the board is settled. The Tournament tab shows
        // the same round the Display window does, from the same shared monitor.
        RefreshLiveRound();
    }

    /// <summary>The live round's projections, delegated to the shared monitor so the bindings and
    /// tests here keep the names they always had.</summary>
    public LiveRoundSummary? LiveRound => Live.LiveRound;

    /// <summary>True while there is a round to call live, which gates the tab's live-round panel.</summary>
    public bool HasLiveRound => Live.HasLiveRound;

    public string LiveRoundTitle => Live.LiveRoundTitle;

    public string LiveRoundScheduleLine => Live.LiveRoundScheduleLine;

    public string LiveRoundCountdown => Live.LiveRoundCountdown;

    public string LiveRoundCountdownCaption => Live.LiveRoundCountdownCaption;

    /// <summary>True from the round's sudden-death time on: the countdown turns red and the round's
    /// unfinished boxes carry the sudden-death flag.</summary>
    public bool IsLiveRoundSuddenDeath => Live.IsLiveRoundSuddenDeath;

    public bool IsLiveRoundWaiting => Live.IsLiveRoundWaiting;

    public bool IsLiveRoundApproachingSuddenDeath => Live.IsLiveRoundApproachingSuddenDeath;

    public string LiveRoundWarningText => Live.LiveRoundWarningText;

    /// <summary>The live round as a table sheet - its unfinished matches in match order, each with a
    /// table picker and Start, plus a strip of every table's free/picked/live state. Null when there
    /// is no round to work (no tournament, a format with no rounds, or every round played out).</summary>
    public RoundTableSheetViewModel? RoundSheet { get; private set; }

    public bool HasRoundSheet => RoundSheet is not null;

    /// <summary>Re-reads the live round against the current clock, flagging this tab's board. Called
    /// by every board rebuild and by tests that move the clock forward.</summary>
    public void RefreshLiveRound()
    {
        Live.Refresh(State.ActiveTournament, Bracket);
        RoundSheet = RoundTableSheetBuilder.Build(State.ActiveTournament, State.Rounds, Live.LiveStage);
        OnPropertyChanged(nameof(RoundSheet));
        OnPropertyChanged(nameof(HasRoundSheet));
        SyncLiveRoundStartText();
        RebuildUpcomingRoundStarts();
    }

    /// <summary>
    /// Assigns tables to the whole live round in one action: its matches still to start take the free
    /// tables in match order. The per-row pickers stay for a change, and a match that already has a
    /// pick keeps it; if the tables run out the rest keep waiting and the status line says so.
    /// </summary>
    [RelayCommand]
    private async Task AssignRoundTablesAsync()
    {
        if (RoundSheet is not { } sheet || State.ActiveTournament is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        var assigned = await State.AssignRoundTablesAsync(sheet.Matches.Select(r => r.Match).ToList());
        if (State.TableAssignmentError.Length > 0)
        {
            return; // the failed write is already on the status line
        }

        if (assigned == 0)
        {
            StatusMessage = "No table assigned: every match still to start already has one, or every table is in play or picked for another match.";
            return;
        }

        var waiting = sheet.Matches.Count(r => r.Match.IsStartable && r.Match.SelectedTableId is null);
        StatusMessage = waiting > 0
            ? $"Assigned {assigned} table{(assigned == 1 ? string.Empty : "s")} - {waiting} still waiting for a free table."
            : $"Assigned a table to every match still to start in {sheet.Title}.";
    }

    /// <summary>The live round's published start, as typed on this tab: the director can publish or
    /// correct a start from the board they are running the tournament on, without reopening the
    /// Tournament Settings form (which only accepts a tournament that has not started yet).</summary>
    [ObservableProperty]
    private string _liveRoundStartText = string.Empty;

    /// <summary>"...is not a valid date/time" while the typed start cannot be parsed, empty otherwise.</summary>
    [ObservableProperty]
    private string _liveRoundStartError = string.Empty;

    /// <summary>The start as last shown or saved, so a rebuild refreshes the box without overwriting a
    /// start the director is part-way through typing.</summary>
    private string _liveRoundStartLoaded = string.Empty;

    private void SyncLiveRoundStartText()
    {
        var published = Live.LiveRound?.StartsAtLocal is { } startsAt
            ? startsAt.ToString("M/d h:mm tt", System.Globalization.CultureInfo.CurrentCulture)
            : string.Empty;

        // Only take the published value when the box is empty or still shows what was last loaded;
        // anything else is the director's own typing and has to survive a rebuild or a tick.
        if (string.IsNullOrWhiteSpace(LiveRoundStartText) || LiveRoundStartText == _liveRoundStartLoaded)
        {
            LiveRoundStartText = published;
            _liveRoundStartLoaded = published;
        }
    }

    /// <summary>
    /// Publishes the typed start onto the live round's own schedule entry - creating it when the round
    /// had none, removing it when the box is cleared. Everything downstream (the countdown on both
    /// screens, the sudden-death time, the board's flags) is derived from the saved entry, so this is
    /// the whole edit.
    /// </summary>
    [RelayCommand]
    private async Task SaveLiveRoundStartAsync()
    {
        if (State.ActiveTournament is not { } tournament || Live.LiveStage is not { } stage)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        var error = await PublishStartAsync(tournament, stage, LiveRoundStartText);
        if (error is not null)
        {
            LiveRoundStartError = error;
            return;
        }

        LiveRoundStartError = string.Empty;
        var saved = PublishedStartText(tournament, stage);
        LiveRoundStartText = saved;
        _liveRoundStartLoaded = saved;

        RefreshLiveRound();
    }

    /// <summary>
    /// The printed rounds still ahead of the live one, each with its own start box: the stages after
    /// the round being played that still have matches to play. A start published here is saved onto
    /// that stage's own schedule entry, so the round already knows its start when it becomes live -
    /// the countdown, the sudden-death time and the Display's strip pick it up at that moment.
    /// </summary>
    public ObservableCollection<UpcomingRoundStartViewModel> UpcomingRoundStarts { get; } = new();

    /// <summary>True while a round ahead of the live one is left to schedule.</summary>
    public bool HasUpcomingRoundStarts => UpcomingRoundStarts.Count > 0;

    private async Task SaveUpcomingRoundStartAsync(UpcomingRoundStartViewModel row)
    {
        if (State.ActiveTournament is not { } tournament || row is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        var error = await PublishStartAsync(tournament, row.Stage, row.StartText);
        if (error is not null)
        {
            row.Error = error;
            return;
        }

        row.Error = string.Empty;
        var saved = PublishedStartText(tournament, row.Stage);
        row.StartText = saved;
        row.Loaded = saved;

        RefreshLiveRound();
    }

    /// <summary>
    /// Publishes (or clears) one stage's official start: the entry is created when the stage had none
    /// and removed when the box is left blank. Everything downstream - both countdowns, the
    /// sudden-death time, the board's flags - is derived from the saved entry, so this is the whole
    /// edit. Returns the message to show, or null once it is saved.
    /// </summary>
    private async Task<string?> PublishStartAsync(Tournament tournament, RoundStage stage, string typed)
    {
        var text = (typed ?? string.Empty).Trim();
        DateTime? startsAt = null;
        if (text.Length > 0)
        {
            if (!RoundScheduleRowViewModel.TryParseStart(text, out var parsed))
            {
                return $"\"{text}\" is not a valid date/time - try 3/14 9:00 AM.";
            }

            startsAt = parsed;
        }

        var entry = RoundScheduleService.FindFor(tournament.RoundSchedule, stage.Side, stage.RoundNumber);
        var previousStart = entry?.StartsAtLocal;

        if (startsAt is null)
        {
            if (entry is not null)
            {
                tournament.RoundSchedule.Remove(entry);
                _tournamentRepository.TrackRemoved(entry);
                await _tournamentRepository.SaveChangesAsync();
                State.NotifyRoundScheduleChanged();
            }

            StatusMessage = $"{stage.Title} has no published start.";
            return null;
        }

        if (entry is null)
        {
            entry = new RoundScheduleEntry
            {
                TournamentId = tournament.Id,
                Side = stage.Side,
                RoundNumber = stage.RoundNumber,
            };
            tournament.RoundSchedule.Add(entry);
            _tournamentRepository.TrackNew(entry);
        }

        entry.StartsAtLocal = startsAt.Value;

        // A start that moves takes the rounds after it with it, keeping the sheet's spacing: pushing
        // one round back an hour is a decision about the evening, not just that round. Without the
        // shift the later rounds would keep their old times, and the Display would announce
        // sudden-death times the sheet no longer runs to. A first-time start has nothing to move.
        var shifted = previousStart is { } previous && previous != startsAt.Value
            ? RoundScheduleService.ShiftLaterStarts(
                tournament.RoundSchedule,
                RoundScheduleService.StagesFor(tournament.Format),
                stage,
                startsAt.Value - previous)
            : Array.Empty<RoundScheduleEntry>();

        await _tournamentRepository.SaveChangesAsync();
        var published = PublishedStartText(tournament, stage);
        StatusMessage = shifted.Count == 0
            ? $"{stage.Title} now starts {published}."
            : $"{stage.Title} now starts {published} - "
              + (shifted.Count == 1 ? "1 later round" : $"{shifted.Count} later rounds") + " moved with it.";
        State.NotifyRoundScheduleChanged();
        return null;
    }

    /// <summary>A stage's published start as the boxes show it, or empty when it has none.</summary>
    private static string PublishedStartText(Tournament tournament, RoundStage stage) =>
        RoundScheduleService.FindFor(tournament.RoundSchedule, stage.Side, stage.RoundNumber)
            ?.StartsAtLocal.ToString("M/d h:mm tt", System.Globalization.CultureInfo.CurrentCulture)
        ?? string.Empty;

    /// <summary>
    /// Keeps the upcoming-round editors in step with the board: rows appear as the live round moves
    /// on, disappear once a stage has been played out, and always read in printed order. A row the
    /// director is part-way through typing keeps its text, the same rule as the live round's box.
    /// </summary>
    private void RebuildUpcomingRoundStarts()
    {
        var tournament = State.ActiveTournament;
        var upcoming = tournament is null
            ? (IReadOnlyList<RoundStage>)Array.Empty<RoundStage>()
            : RoundScheduleService.UpcomingStages(
                tournament.Bracket, RoundScheduleService.StagesFor(tournament.Format), Live.LiveStage);

        for (var i = UpcomingRoundStarts.Count - 1; i >= 0; i--)
        {
            if (!upcoming.Contains(UpcomingRoundStarts[i].Stage))
            {
                UpcomingRoundStarts.RemoveAt(i);
            }
        }

        for (var i = 0; i < upcoming.Count; i++)
        {
            var stage = upcoming[i];
            var row = UpcomingRoundStarts.FirstOrDefault(r => r.Stage == stage);
            if (row is null)
            {
                UpcomingRoundStarts.Insert(i, new UpcomingRoundStartViewModel(
                    stage, PublishedStartText(tournament!, stage), SaveUpcomingRoundStartAsync));
                continue;
            }

            if (string.IsNullOrWhiteSpace(row.StartText) || row.StartText == row.Loaded)
            {
                var published = PublishedStartText(tournament!, stage);
                row.StartText = published;
                row.Loaded = published;
            }

            var from = UpcomingRoundStarts.IndexOf(row);
            if (from != i)
            {
                UpcomingRoundStarts.Move(from, i);
            }
        }

        OnPropertyChanged(nameof(HasUpcomingRoundStarts));
    }

    public async Task InitializeAsync()
    {
        await State.LoadTournamentsAsync();
        await LoadEntrantCandidatesAsync();
        await LoadTeamCandidatesAsync();
    }

    [RelayCommand]
    public async Task LoadTournamentsAsync() => await State.LoadTournamentsAsync();

    /// <summary>
    /// Reloads the tournament summary list, e.g. after a status change, and re-points
    /// SelectedTournamentSummary at the same (identity-mapped) tournament so the ListBox
    /// selection survives the refresh instead of being cleared.
    /// </summary>
    private async Task RefreshTournamentSummaryAsync()
    {
        var selectedId = SelectedTournamentSummary?.Id;
        await State.LoadTournamentsAsync();
        if (selectedId is not null)
        {
            SelectedTournamentSummary = State.Tournaments.FirstOrDefault(t => t.Id == selectedId);
        }
    }

    [RelayCommand]
    public async Task LoadEntrantCandidatesAsync()
    {
        var players = await _playerRepository.GetAllAsync();
        EntrantCandidates.Clear();
        foreach (var player in players)
        {
            var item = new PlayerSelectionItem(player);
            item.PropertyChanged += OnEntrantCandidateSelectionChanged;
            EntrantCandidates.Add(item);
        }
        RefreshEntrantCandidateRatings();
    }

    [RelayCommand]
    public async Task LoadTeamCandidatesAsync()
    {
        var teams = await _teamRepository.GetAllAsync();
        TeamCandidates.Clear();
        foreach (var team in teams)
        {
            var item = new TeamSelectionItem(team);
            item.PropertyChanged += OnEntrantCandidateSelectionChanged;
            TeamCandidates.Add(item);
        }

        AvailableDivisionFilters.Clear();
        AvailableDivisionFilters.Add(AllFilterOption);
        foreach (var division in teams.Select(t => t.Division).Where(d => !string.IsNullOrWhiteSpace(d)).Distinct().OrderBy(d => d))
        {
            AvailableDivisionFilters.Add(division!);
        }

        AvailableLocationFilters.Clear();
        AvailableLocationFilters.Add(AllFilterOption);
        foreach (var location in teams.Select(t => t.Location).Where(l => !string.IsNullOrWhiteSpace(l)).Distinct().OrderBy(l => l))
        {
            AvailableLocationFilters.Add(location!);
        }

        // Clearing/rebuilding the two lists above resets each ComboBox's SelectedItem to null
        // (a Reset notification deselects everything), which would otherwise leave the
        // Division/Location filters stuck excluding every team. Re-assert the "no filter"
        // default now that both lists are back in a valid state.
        TeamDivisionFilter = AllFilterOption;
        TeamLocationFilter = AllFilterOption;
    }

    private void OnEntrantCandidateSelectionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerSelectionItem.IsSelected))
        {
            OnPropertyChanged(nameof(TotalEntryFeesDisplay));
        }
    }

    partial void OnSelectedTournamentSummaryChanged(Tournament? value)
    {
        // Picking a different tournament while mid-edit would otherwise leave the form showing
        // one tournament's settings while "Save Settings" quietly writes into another.
        if (IsEditingExistingTournament && _editingTournament?.Id != value?.Id)
        {
            ResetTournamentForm();
        }

        OnPropertyChanged(nameof(CanEditSelectedTournament));
        OnPropertyChanged(nameof(CanEditTournamentMoney));
        OnPropertyChanged(nameof(CanArchiveSelectedTournament));
        OnPropertyChanged(nameof(CanRestoreSelectedTournament));
        _ = SelectTournamentAsync(value?.Id);
    }

    /// <summary>Parses the typed event date, reporting the failure the form shows. Empty is a valid
    /// answer - the date is simply not recorded, and exports say so.</summary>
    public static bool TryParseEventDate(string text, out DateOnly? eventDate, out string? error)
    {
        eventDate = null;
        error = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out var parsed))
        {
            error = $"Event date \"{text.Trim()}\" is not a date - try {DateTime.Today.ToString("d", CultureInfo.CurrentCulture)}.";
            return false;
        }

        eventDate = DateOnly.FromDateTime(parsed);
        return true;
    }

    /// <summary>
    /// Saves the board's event date straight onto the active tournament - at any status. This is
    /// deliberately not the settings-form save: that path clears a tournament's whole content and
    /// rebuilds it, and the day the event was played is a label on the results, not a reason to
    /// redraw a bracket that is already running (or was). Only the date is written.
    /// </summary>
    [RelayCommand]
    private async Task SaveEventDateAsync()
    {
        var tournament = State.ActiveTournament;
        if (tournament is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        if (!TryParseEventDate(ActiveTournamentEventDateText, out var eventDate, out var error))
        {
            StatusMessage = error;
            return;
        }

        tournament.EventDate = eventDate;
        await _tournamentRepository.SaveChangesAsync();

        StatusMessage = eventDate is { } date
            ? $"Event date set to {date.ToString("D", CultureInfo.CurrentCulture)} - the export will print it."
            : "Event date cleared - the export will print the creation date and say it wasn't recorded.";
    }

    /// <summary>
    /// Opens the selected tournament's money for editing (see <see cref="CanEditTournamentMoney"/>).
    /// The tournament is read in full first, so its prize places are the saved ones rather than
    /// whatever a list row happens to hold - a save from an empty list would wipe them.
    /// </summary>
    public async Task<TournamentMoneyViewModel?> BeginMoneyEditAsync()
    {
        var selected = SelectedTournamentSummary ?? State.ActiveTournament;
        if (selected is null)
        {
            return null;
        }

        var tournament = await _tournamentRepository.GetByIdAsync(selected.Id);
        return tournament is null
            ? null
            : new TournamentMoneyViewModel(tournament, async () =>
            {
                // A Paid tick is written on the entrant at once; this saves it and re-reads the
                // board's payout rows so the "(paid)" note appears without closing the window.
                await _tournamentRepository.SaveChangesAsync();
                State.RefreshMoneySummary();
            });
    }

    /// <summary>
    /// Writes the entry fee, the host's cut and the paid places of an existing tournament - at any
    /// status, and without the settings form's clear-and-rebuild. Only these money values change: the
    /// entrants, tables, bracket, schedule and every result are left alone. Returns the status line,
    /// or null when the typed money was refused.
    /// </summary>
    public async Task<string?> SaveMoneySettingsAsync(TournamentMoneyViewModel editor)
    {
        if (editor.Error is { } error)
        {
            StatusMessage = error;
            return null;
        }

        var tournament = editor.Tournament;
        tournament.EntryFee = editor.EntryFee;
        tournament.HostFeePercentage = editor.HostFeePercentage;

        // The places are replaced, not edited row by row: a place can disappear (fewer paid places),
        // so the old rows go and the new set is written - tracked explicitly, because the parent is
        // already tracked and EF can't infer that a child added to its collection is new.
        foreach (var place in tournament.PrizePlaces.ToList())
        {
            _tournamentRepository.TrackRemoved(place);
        }
        tournament.PrizePlaces.Clear();
        foreach (var place in editor.BuildPrizePlaces())
        {
            tournament.PrizePlaces.Add(place);
            _tournamentRepository.TrackNew(place);
        }

        await _tournamentRepository.SaveChangesAsync();

        // The new fee and places change what every place pays, so the window's paid list re-reads
        // them - a recorded payment stays on its entrant and is named against the new amount.
        editor.RefreshPayments();

        // The board reads the pot, the payout rows and the roster's collected line straight off the
        // tournament, so they are re-read here. Nothing about the rounds changed, so no bracket work.
        State.RefreshMoneySummary();
        RefreshTournamentLifecycleFlags();

        var message = editor.PayoutPlaceCount == 0
            ? $"Saved the money for '{tournament.Name}': {editor.EntryFee:C0} an entrant, "
                + $"{editor.HostFeePercentage:0.##}% host cut, no prize places."
            : $"Saved the money for '{tournament.Name}': {editor.EntryFee:C0} an entrant, "
                + $"{editor.HostFeePercentage:0.##}% host cut, {editor.PayoutPlaceCount} paid "
                + $"{(editor.PayoutPlaceCount == 1 ? "place" : "places")}.";

        StatusMessage = message;
        return message;
    }

    /// <summary>True when the active tournament's entrants are Teams, for the post-creation "Add" picker.</summary>
    public bool ActiveTournamentUsesTeams => State.ActiveTournament?.UsesTeams ?? false;

    /// <summary>True when the active tournament's entrants are individual Players (the default).</summary>
    public bool ActiveTournamentUsesPlayers => !ActiveTournamentUsesTeams;

    private async Task SelectTournamentAsync(Guid? tournamentId)
    {
        try
        {
            await State.SelectTournamentAsync(tournamentId);
            await RefreshAddablePlayersAsync();
            await RefreshAddableTeamsAsync();
            OnPropertyChanged(nameof(ActiveTournamentUsesTeams));
            OnPropertyChanged(nameof(ActiveTournamentUsesPlayers));
            RefreshTournamentLifecycleFlags();
            ActiveTournamentEventDateText =
                State.ActiveTournament?.EventDate?.ToString("d", CultureInfo.CurrentCulture) ?? string.Empty;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load tournament: {ex.Message}";
        }
    }

    private async Task RefreshAddablePlayersAsync()
    {
        AddablePlayers.Clear();
        var tournament = State.ActiveTournament;
        if (tournament is null)
        {
            return;
        }

        var existingPlayerIds = tournament.Entrants.Select(e => e.PlayerId).ToHashSet();
        var players = await _playerRepository.GetAllAsync();
        foreach (var player in players.Where(p => !existingPlayerIds.Contains(p.Id)))
        {
            AddablePlayers.Add(player);
        }
    }

    private async Task RefreshAddableTeamsAsync()
    {
        AddableTeams.Clear();
        var tournament = State.ActiveTournament;
        if (tournament is null)
        {
            return;
        }

        var existingTeamIds = tournament.Entrants.Select(e => e.TeamId).ToHashSet();
        var teams = await _teamRepository.GetAllAsync();
        foreach (var team in teams.Where(t => !existingTeamIds.Contains(t.Id)))
        {
            AddableTeams.Add(team);
        }
    }

    /// <summary>Recomputes every derived flag that depends on the active tournament's current
    /// lifecycle state (CanAddEntrant, CanReshuffleBracket, CanEditSelectedTournament) - call
    /// this anywhere that state could change: selecting a tournament, adding an entrant, or
    /// starting a match.</summary>
    private void RefreshTournamentLifecycleFlags()
    {
        var tournament = State.ActiveTournament;

        CanAddEntrant = ComputeCanAddEntrant(tournament);
        OnPropertyChanged(nameof(CanAddEntrant));

        CanReshuffleBracket = tournament is not null
            && tournament.Status == TournamentStatus.NotStarted
            && tournament.Format is TournamentFormat.SingleElimination or TournamentFormat.DoubleElimination
                or TournamentFormat.ModifiedSingleElimination or TournamentFormat.RoundRobin;
        OnPropertyChanged(nameof(CanReshuffleBracket));

        OnPropertyChanged(nameof(IsActiveTournamentLocked));
        OnPropertyChanged(nameof(CanLockActiveTournament));
        OnPropertyChanged(nameof(CanUnlockActiveTournament));
        OnPropertyChanged(nameof(CanChangeActiveTournament));

                OnPropertyChanged(nameof(CanEditSelectedTournament));
        OnPropertyChanged(nameof(CanEditTournamentMoney));
        OnPropertyChanged(nameof(CanArchiveSelectedTournament));
        OnPropertyChanged(nameof(CanRestoreSelectedTournament));


        OnPropertyChanged(nameof(CanExportTournament));
        OnPropertyChanged(nameof(HasActiveTournament));

        // The field itself - who is in it, what they have paid, who has withdrawn - follows the same
        // lifecycle points (a selection, a new entrant, a withdrawal), so it is refreshed here.
        RebuildEntrantRoster();
    }

    /// <summary>
    /// Rebuilds the entry roster for the active tournament. Separate from the board rebuild on purpose:
    /// a Paid tick changes money, not a match, and rebuilding this collection while its own checkbox is
    /// committing would undo the tick (the v0.66 picker trap, in a CheckBox).
    /// </summary>
    private void RebuildEntrantRoster()
    {
        Entrants.Clear();
        var tournament = State.ActiveTournament;
        if (tournament is not null && tournament.Format != TournamentFormat.RingGame)
        {
            // A withdrawal needs a match to forfeit, and a completed event's results are final until it
            // is reopened - so the button is only offered where it can actually do its job.
            var canWithdraw = tournament.Status != TournamentStatus.Completed
                && tournament.Format is TournamentFormat.SingleElimination or TournamentFormat.DoubleElimination
                    or TournamentFormat.ModifiedSingleElimination or TournamentFormat.RoundRobin;

            foreach (var entrant in tournament.Entrants
                         .OrderBy(e => e.IsWaitlisted)
                         .ThenBy(e => e.SeedNumber ?? int.MaxValue)
                         .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase))
            {
                var row = new EntrantRosterRowViewModel(entrant, tournament.EntryFee, canWithdraw)
                {
                    IsLocked = tournament.IsLocked
                };
                row.PaidChanged += OnRosterPaidChanged;
                Entrants.Add(row);
            }
        }

        UpdateEntrantRosterSummary();
        OnPropertyChanged(nameof(HasEntrantRoster));
    }

    /// <summary>"$360 of $400 collected · 2 unpaid · 1 withdrawn", or just the field size for a free
    /// tournament. Waitlisted entrants don't count as unpaid - they aren't in the bracket yet.</summary>
    private void UpdateEntrantRosterSummary()
    {
        var tournament = State.ActiveTournament;
        if (tournament is null)
        {
            EntrantRosterSummary = string.Empty;
            return;
        }

        var parts = new List<string>();
        if (tournament.EntryFee > 0)
        {
            var collected = PrizePayoutService.TotalEntryFeesCollected(tournament);
            var expected = PrizePayoutService.TotalEntryFees(tournament);
            var unpaid = tournament.Entrants.Count(e => !e.IsWaitlisted && e.EntryFeePaid <= 0);
            parts.Add($"{collected:C0} of {expected:C0} collected");
            if (unpaid > 0)
            {
                parts.Add(unpaid == 1 ? "1 unpaid" : $"{unpaid} unpaid");
            }
        }
        else
        {
            var count = tournament.Entrants.Count;
            parts.Add(count == 1 ? "1 entrant" : $"{count} entrants");
        }

        var withdrawn = tournament.Entrants.Count(e => e.IsWithdrawn);
        if (withdrawn > 0)
        {
            parts.Add(withdrawn == 1 ? "1 withdrawn" : $"{withdrawn} withdrawn");
        }

        EntrantRosterSummary = string.Join("  ·  ", parts);
    }

    private void OnRosterPaidChanged(object? sender, EventArgs e) =>
        EntryFeeSave = SaveEntryFeeAsync(sender as EntrantRosterRowViewModel);

    private async Task SaveEntryFeeAsync(EntrantRosterRowViewModel? row)
    {
        if (State.ActiveTournament is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        try
        {
            await _tournamentRepository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Couldn't save the entry fee: {ex.Message}";
            return;
        }

        UpdateEntrantRosterSummary();
        State.RefreshMoneySummary();
        StatusMessage = row is null
            ? "Entry fee updated."
            : $"{row.DisplayName}: {(row.IsPaid ? "entry fee recorded as paid" : "entry fee marked unpaid")}.";
    }

    private static bool ComputeCanAddEntrant(Tournament? tournament)
    {
        if (tournament is null)
        {
            return false;
        }

        return tournament.Format switch
        {
            TournamentFormat.RingGame => tournament.RingGame is not null
                && tournament.RingGame.LedgerEntries.All(l => l.Type == RingLedgerEntryType.BuyIn),
            TournamentFormat.ChipTournament => tournament.ChipGame is not null && tournament.ChipGame.Entries.Count == 0,
            // First-round byes are materialized as *Completed* matches the moment the bracket is
            // generated (see BracketGenerationService.MaterializeRound1Match), so counting them as
            // "played" would disable adding entrants for exactly the field sizes whose bracket has
            // byes: any non-power-of-two Single Elimination, and 6/7-entrant Modified Single
            // Elimination pods. Only a real match (two entrants) starting or finishing locks the
            // field, so ignore byes here.
            _ => tournament.Matches.All(m => m.Status == MatchStatus.Scheduled || m.IsBye)
        };
    }

    [RelayCommand]
    private async Task AddEntrantAsync()
    {
        var tournament = State.ActiveTournament;
        if (tournament is null || !CanAddEntrant)
        {
            return;
        }

        TournamentEntrant newEntrant;
        string addedName;
        if (tournament.UsesTeams)
        {
            var team = SelectedTeamToAdd;
            if (team is null)
            {
                return;
            }
            newEntrant = new TournamentEntrant { TournamentId = tournament.Id, TeamId = team.Id, Team = team };
            addedName = team.Name;
        }
        else
        {
            var player = SelectedPlayerToAdd;
            if (player is null)
            {
                return;
            }
            newEntrant = new TournamentEntrant { TournamentId = tournament.Id, PlayerId = player.Id, Player = player };
            addedName = player.FullName;
        }

        var newTotal = tournament.Entrants.Count + 1;
        // Double elimination accepts any count >= 2: the bracket plays the largest power of two that
        // fits and the overflow (lowest seeds) is waitlisted until the field reaches the next power
        // of two (see BracketGenerationService.GenerateDoubleElimination). No count is rejected here.

        if (tournament.Format == TournamentFormat.ModifiedSingleElimination && !BracketGenerationService.IsValidModifiedSingleEliminationCount(newTotal))
        {
            StatusMessage = "Modified Single Elimination needs entrants that split into brackets of 6-8 (6-8, 12-16, 18-24, ...) - 9-11 and 17 can't fill a second bracket to 6.";
            return;
        }

        try
        {
            tournament.Entrants.Add(newEntrant);
            _tournamentRepository.TrackNew(newEntrant);

            switch (tournament.Format)
            {
                case TournamentFormat.RoundRobin:
                    RegenerateRoundRobin(tournament);
                    break;
                case TournamentFormat.SingleElimination:
                    RegenerateBracket(tournament, _bracketService.GenerateSingleElimination);
                    break;
                case TournamentFormat.DoubleElimination:
                    RegenerateBracket(tournament, _bracketService.GenerateDoubleElimination);
                    break;
                case TournamentFormat.ModifiedSingleElimination:
                    RegenerateBracket(tournament, _bracketService.GenerateModifiedSingleElimination);
                    break;
                case TournamentFormat.RingGame:
                    AddRingEntrant(tournament, newEntrant);
                    break;
                case TournamentFormat.ChipTournament:
                    // No further state: ChipGameService derives standings/chips from the log
                    // alone, so an entrant with zero log entries already shows starting chips.
                    break;
            }

            await _tournamentRepository.SaveChangesAsync();

            // Reload rather than RebuildRounds() off the in-memory graph: the freshly generated
            // Match/BracketNode objects only have Player1EntrantId/Player2EntrantId set, not the
            // Player1Entrant/Player2Entrant navigation MatchRowViewModel reads names from - only a
            // full GetByIdAsync (with its Include chain) populates those.
            await State.SelectTournamentAsync(tournament.Id);
            await RefreshAddablePlayersAsync();
            await RefreshAddableTeamsAsync();
            RefreshTournamentLifecycleFlags();
            SelectedPlayerToAdd = null;
            SelectedTeamToAdd = null;
            StatusMessage = $"Added {addedName}.{DoubleEliminationWaitlistSuffix(tournament)}";
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private void RegenerateRoundRobin(Tournament tournament, bool forceRandomSeed = false)
    {
        foreach (var oldMatch in tournament.Matches.ToList())
        {
            _tournamentRepository.TrackRemoved(oldMatch);
        }
        tournament.Matches.Clear();

        if (forceRandomSeed)
        {
            SeedingService.RandomDraw(tournament.Entrants);
        }
        else
        {
            SeedingService.AssignSeeds(tournament.Entrants, tournament.SeedingRatingSystem ?? RatingSystem.Fargo);
        }
        _roundRobinService.GenerateSchedule(tournament);

        foreach (var newMatch in tournament.Matches)
        {
            _tournamentRepository.TrackNew(newMatch);
        }
    }

    /// <summary>A trailing " N playing, M waitlisted ..." note for a double-elimination tournament
    /// whose field isn't yet a power of two, or empty otherwise (any other format, or a field that
    /// exactly fills the bracket). Appended to the "Added ..." status so the director sees at a
    /// glance who's in the bracket and how many more entrants would admit the whole waitlist.</summary>
    private static string DoubleEliminationWaitlistSuffix(Tournament tournament)
    {
        if (tournament.Format != TournamentFormat.DoubleElimination)
        {
            return string.Empty;
        }

        var count = tournament.Entrants.Count;
        var waitlisted = BracketGenerationService.DoubleEliminationWaitlistCount(count);
        if (waitlisted == 0)
        {
            return string.Empty;
        }

        var playing = BracketGenerationService.DoubleEliminationBracketSize(count);
        var nextSize = playing * 2;
        var needed = nextSize - count;
        return $" {playing} playing, {waitlisted} on the waitlist - add {needed} more to fill a {nextSize}-player bracket.";
    }

    private void RegenerateBracket(Tournament tournament, Func<Tournament, BracketDetail> generate, bool forceRandomSeed = false)
    {
        if (tournament.Bracket is not null)
        {
            foreach (var node in tournament.Bracket.Nodes.ToList())
            {
                _tournamentRepository.TrackRemoved(node);
            }
            _tournamentRepository.TrackRemoved(tournament.Bracket);
            tournament.Bracket = null;
        }

        foreach (var oldMatch in tournament.Matches.ToList())
        {
            _tournamentRepository.TrackRemoved(oldMatch);
        }
        tournament.Matches.Clear();

        if (forceRandomSeed)
        {
            SeedingService.RandomDraw(tournament.Entrants);
        }
        else
        {
            SeedingService.AssignSeeds(tournament.Entrants, tournament.SeedingRatingSystem ?? RatingSystem.Fargo);
        }
        var bracket = generate(tournament);

        _tournamentRepository.TrackNew(bracket);
        foreach (var node in bracket.Nodes)
        {
            _tournamentRepository.TrackNew(node);
        }
        foreach (var match in tournament.Matches)
        {
            _tournamentRepository.TrackNew(match);
        }
    }

    /// <summary>
    /// Regenerates the active tournament's bracket/schedule from a fresh 100% random shuffle of
    /// its existing entrants, ignoring the tournament's configured seeding entirely - only
    /// available while the tournament is NotStarted (see CanReshuffleBracket); once a match has
    /// actually started, the field is locked in for good.
    /// </summary>
    [RelayCommand]
    private async Task ReshuffleBracketAsync()
    {
        var tournament = State.ActiveTournament;
        if (tournament is null || tournament.Status != TournamentStatus.NotStarted)
        {
            return;
        }

        switch (tournament.Format)
        {
            case TournamentFormat.RoundRobin:
                RegenerateRoundRobin(tournament, forceRandomSeed: true);
                break;
            case TournamentFormat.SingleElimination:
                RegenerateBracket(tournament, _bracketService.GenerateSingleElimination, forceRandomSeed: true);
                break;
            case TournamentFormat.DoubleElimination:
                RegenerateBracket(tournament, _bracketService.GenerateDoubleElimination, forceRandomSeed: true);
                break;
            case TournamentFormat.ModifiedSingleElimination:
                RegenerateBracket(tournament, _bracketService.GenerateModifiedSingleElimination, forceRandomSeed: true);
                break;
            default:
                return;
        }

        await _tournamentRepository.SaveChangesAsync();
        await State.SelectTournamentAsync(tournament.Id);
        StatusMessage = tournament.Format == TournamentFormat.RoundRobin ? "Schedule reshuffled." : "Bracket reshuffled.";
    }

    private void AddRingEntrant(Tournament tournament, TournamentEntrant newEntrant)
    {
        var ringGame = tournament.RingGame!;
        newEntrant.SeedNumber = tournament.Entrants.Count;
        var entry = new RingLedgerEntry
        {
            RingGameDetailId = ringGame.Id,
            EntrantId = newEntrant.Id,
            Type = RingLedgerEntryType.BuyIn,
            Amount = ringGame.BuyInAmount,
            RackNumber = null,
            Sequence = ringGame.LedgerEntries.Count
        };
        ringGame.LedgerEntries.Add(entry);
        _tournamentRepository.TrackNew(entry);
    }

    [RelayCommand]
    private async Task CreateTournamentAsync()
    {
        var useTeams = UseTeams && IsTeamEligibleFormat;
        var selectedPlayers = EntrantCandidates.Where(c => c.IsSelected).ToList();
        var selectedTeams = TeamCandidates.Where(c => c.IsSelected).ToList();
        var entrantCount = useTeams ? selectedTeams.Count : selectedPlayers.Count;

        if (!ValidateTournamentForm(useTeams, entrantCount))
        {
            return;
        }

        var tournament = new Tournament { Name = NewTournamentName };
        var missingRatingCount = PopulateTournamentContent(tournament, useTeams, selectedPlayers, selectedTeams);

        await _tournamentRepository.AddAsync(tournament);

        StatusMessage = missingRatingCount > 0
            ? $"Created '{tournament.Name}' with {tournament.Entrants.Count} entrants ({missingRatingCount} missing a {NewTournamentRatingSystem} rating, seeded last)."
            : $"Created '{tournament.Name}' with {tournament.Entrants.Count} entrants.";

        await FinishCreateOrSaveAsync(tournament);
    }

    /// <summary>
    /// Populates the Tournament Settings form from an existing NotStarted tournament so it can be
    /// edited in place, and switches the form into "Save Settings" mode - called by the Tournament
    /// tab's "Edit Tournament" button (see CanEditSelectedTournament).
    /// </summary>
    public void BeginEditTournament(Tournament tournament)
    {
        _editingTournament = tournament;
        IsEditingExistingTournament = true;

        NewTournamentName = tournament.Name;
        NewTournamentEventDateText = tournament.EventDate?.ToString("d", CultureInfo.CurrentCulture) ?? string.Empty;
        NewTournamentGameType = tournament.GameType;
        NewTournamentFormat = tournament.Format;
        UseTeams = tournament.UsesTeams;
        NewTournamentRatingSystem = tournament.SeedingRatingSystem ?? RatingSystem.Fargo;
        NewTournamentTableCount = tournament.Tables.Count;
        NewEntryFee = tournament.EntryFee;
        NewHostFeePercentage = tournament.HostFeePercentage;

        NewPayoutPlaceCount = tournament.PrizePlaces.Count;
        foreach (var place in tournament.PrizePlaces)
        {
            var input = NewPrizePlaceInputs.FirstOrDefault(p => p.Place == place.Place);
            if (input is not null)
            {
                input.Percentage = place.Percentage;
            }
        }

        if (tournament.RingGame is not null)
        {
            NewRingGameType = tournament.RingGame.GameType;
            NewRingBuyIn = tournament.RingGame.BuyInAmount;
            NewRingFivePayout = tournament.RingGame.FiveBallPayout;
            NewRingNinePayout = tournament.RingGame.NineBallPayout;
        }
        if (tournament.ChipGame is not null)
        {
            NewChipStartingChips = tournament.ChipGame.StartingChips;
            NewChipUsesSkillRanges = tournament.ChipGame.ChipRatingSystem is not null && tournament.ChipGame.StartingRules.Count > 0;
            NewChipRatingSystem = tournament.ChipGame.ChipRatingSystem ?? RatingSystem.Fargo;
            NewChipRanges.Clear();
            foreach (var rule in tournament.ChipGame.StartingRules.OrderBy(r => r.Sequence))
            {
                NewChipRanges.Add(new ChipRangeInputViewModel { MinRating = rule.MinRating, MaxRating = rule.MaxRating, Chips = rule.Chips });
            }
        }

        // Load the saved round schedule after the format/game type assignments above: those fire
        // the form's defaulting (including the APA limit prefill), so the tournament's own saved
        // values have to land last to win.
        SuddenDeathLimitText = tournament.SuddenDeathMinutes?.ToString() ?? string.Empty;
        RebuildRoundScheduleForm();
        foreach (var row in NewRoundScheduleRows)
        {
            var entry = RoundScheduleService.FindFor(tournament.RoundSchedule, row.Side, row.RoundNumber);
            row.StartText = entry is null
                ? string.Empty
                : entry.StartsAtLocal.ToString("M/d h:mm tt", System.Globalization.CultureInfo.CurrentCulture);
        }

        var playerIds = tournament.Entrants.Where(e => e.PlayerId is not null).Select(e => e.PlayerId!.Value).ToHashSet();
        var teamIds = tournament.Entrants.Where(e => e.TeamId is not null).Select(e => e.TeamId!.Value).ToHashSet();
        foreach (var candidate in EntrantCandidates)
        {
            candidate.IsSelected = playerIds.Contains(candidate.Player.Id);
        }
        foreach (var candidate in TeamCandidates)
        {
            candidate.IsSelected = teamIds.Contains(candidate.Team.Id);
        }

        StatusMessage = $"Editing '{tournament.Name}'.";
    }

    /// <summary>
    /// Saves the Tournament Settings form back onto the tournament currently being edited (see
    /// BeginEditTournament) - wipes its existing entrants/tables/bracket/schedule/prize places/
    /// ring or chip detail and rebuilds all of it fresh from the form, exactly like creating a
    /// tournament from scratch, but reusing the same tournament record/Id.
    /// </summary>
    [RelayCommand]
    private async Task SaveTournamentSettingsAsync()
    {
        var tournament = _editingTournament;
        if (tournament is null)
        {
            return;
        }

        var useTeams = UseTeams && IsTeamEligibleFormat;
        var selectedPlayers = EntrantCandidates.Where(c => c.IsSelected).ToList();
        var selectedTeams = TeamCandidates.Where(c => c.IsSelected).ToList();
        var entrantCount = useTeams ? selectedTeams.Count : selectedPlayers.Count;

        if (!ValidateTournamentForm(useTeams, entrantCount))
        {
            return;
        }

        ClearTournamentContent(tournament);
        var missingRatingCount = PopulateTournamentContent(tournament, useTeams, selectedPlayers, selectedTeams);

        await _tournamentRepository.SaveChangesAsync();

        StatusMessage = missingRatingCount > 0
            ? $"Saved '{tournament.Name}' with {tournament.Entrants.Count} entrants ({missingRatingCount} missing a {NewTournamentRatingSystem} rating, seeded last)."
            : $"Saved '{tournament.Name}' with {tournament.Entrants.Count} entrants.";

        await FinishCreateOrSaveAsync(tournament);
    }

    /// <summary>Validates the Tournament Settings form, setting StatusMessage and returning false
    /// on the first failure - shared by both CreateTournamentAsync and SaveTournamentSettingsAsync
    /// so the two stay in lockstep.</summary>
    private bool ValidateTournamentForm(bool useTeams, int entrantCount)
    {
        if (string.IsNullOrWhiteSpace(NewTournamentName))
        {
            StatusMessage = "Enter a tournament name.";
            return false;
        }

        if (!TryParseEventDate(NewTournamentEventDateText, out _, out var eventDateError))
        {
            StatusMessage = eventDateError;
            return false;
        }

        if (entrantCount < 2)
        {
            StatusMessage = useTeams ? "Select at least 2 teams." : "Select at least 2 players.";
            return false;
        }

        // Double Elimination accepts any count >= 2: the bracket runs the largest power of two that
        // fits and waitlists the overflow (see BracketGenerationService.GenerateDoubleElimination).

        if (NewTournamentFormat == TournamentFormat.ModifiedSingleElimination && !BracketGenerationService.IsValidModifiedSingleEliminationCount(entrantCount))
        {
            StatusMessage = "Modified Single Elimination needs entrants that split into brackets of 6-8 (6-8, 12-16, 18-24, ...).";
            return false;
        }

        if (NewTournamentFormat != TournamentFormat.RingGame && NewTournamentTableCount < 1)
        {
            StatusMessage = "Enter the number of available tables.";
            return false;
        }

        if (ShowRoundSchedule)
        {
            if (!string.IsNullOrWhiteSpace(SuddenDeathLimitText)
                && (!int.TryParse(SuddenDeathLimitText, out var suddenDeathMinutes) || suddenDeathMinutes < 1))
            {
                StatusMessage = "Sudden death must be a whole number of minutes, or blank to turn it off.";
                return false;
            }

            foreach (var row in NewRoundScheduleRows)
            {
                if (row.HasStartText && !row.TryGetStartsAt(out _))
                {
                    StatusMessage = $"{row.Title}: enter the official start as a local date and time, e.g. 3/14 9:00 AM.";
                    return false;
                }
            }
        }

        if (IsCreatingChipTournament)
        {
            if (NewChipStartingChips < 1)
            {
                StatusMessage = "Starting chips must be at least 1.";
                return false;
            }
            if (NewChipUsesSkillRanges)
            {
                if (NewChipRanges.Count == 0)
                {
                    StatusMessage = "Add at least one chip range, or turn off skill-based chips.";
                    return false;
                }
                foreach (var range in NewChipRanges)
                {
                    if (range.Chips < 1)
                    {
                        StatusMessage = "Each chip range needs at least 1 chip.";
                        return false;
                    }
                    if (range.MinRating is int min && range.MaxRating is int max && min > max)
                    {
                        StatusMessage = "A chip range's minimum can't be greater than its maximum.";
                        return false;
                    }
                }
            }
        }

        if (ShowEntryFeeSection)
        {
            if (NewEntryFee < 0)
            {
                StatusMessage = "Entry fee can't be negative.";
                return false;
            }
            if (NewHostFeePercentage < 0 || NewHostFeePercentage > 100)
            {
                StatusMessage = "Host fee percentage must be between 0 and 100.";
                return false;
            }
            if (!IsPrizePlacePercentageValid)
            {
                StatusMessage = $"Prize place percentages must add up to 100% (currently {PrizePlacePercentageTotal:0.##}%).";
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Builds a tournament's full owned content (entrants, tables, prize places, and the
    /// format-specific bracket/schedule/ring/chip setup) from the create/edit form fields, onto a
    /// Tournament whose Id is already set - either a brand-new one about to be AddAsync'd (which
    /// cascades every reachable new entity to Added automatically), or an existing tracked one
    /// whose previous content was just cleared (see ClearTournamentContent). Either way every new
    /// child gets an explicit TrackNew: for the existing-tournament case the parent is already
    /// tracked (Unchanged), so EF can't infer that a child added to its navigation collection is
    /// new - and doing the same for the brand-new case is harmless, since these child entities
    /// only carry a plain Guid TournamentId (no Tournament navigation property), so marking them
    /// Added early never accidentally graph-walks into (and re-adds) the parent.
    /// </summary>
    private int PopulateTournamentContent(Tournament tournament, bool useTeams, List<PlayerSelectionItem> selectedPlayers, List<TeamSelectionItem> selectedTeams)
    {
        tournament.Name = NewTournamentName;
        tournament.EventDate = TryParseEventDate(NewTournamentEventDateText, out var eventDate, out _) ? eventDate : null;
        tournament.GameType = NewTournamentGameType;
        tournament.Format = NewTournamentFormat;
        tournament.UsesTeams = useTeams;
        tournament.SeedingRatingSystem = null;

        if (ShowEntryFeeSection)
        {
            tournament.EntryFee = NewEntryFee;
            tournament.HostFeePercentage = NewHostFeePercentage;
            foreach (var place in NewPrizePlaceInputs)
            {
                var prizePlace = new TournamentPrizePlace { TournamentId = tournament.Id, Place = place.Place, Percentage = place.Percentage };
                tournament.PrizePlaces.Add(prizePlace);
                _tournamentRepository.TrackNew(prizePlace);
            }
        }
        else
        {
            tournament.EntryFee = 0m;
            tournament.HostFeePercentage = 0m;
        }

        if (useTeams)
        {
            foreach (var candidate in selectedTeams)
            {
                var entrant = new TournamentEntrant { TournamentId = tournament.Id, TeamId = candidate.Team.Id, Team = candidate.Team };
                tournament.Entrants.Add(entrant);
                _tournamentRepository.TrackNew(entrant);
            }
        }
        else
        {
            foreach (var candidate in selectedPlayers)
            {
                var entrant = new TournamentEntrant { TournamentId = tournament.Id, PlayerId = candidate.Player.Id, Player = candidate.Player };
                tournament.Entrants.Add(entrant);
                _tournamentRepository.TrackNew(entrant);
            }
        }

        if (NewTournamentFormat != TournamentFormat.RingGame)
        {
            for (var i = 1; i <= NewTournamentTableCount; i++)
            {
                var table = new Table { TournamentId = tournament.Id, Label = $"Table {i}" };
                tournament.Tables.Add(table);
                _tournamentRepository.TrackNew(table);
            }
        }

        tournament.SuddenDeathMinutes = int.TryParse(SuddenDeathLimitText, out var suddenDeathMinutes) && suddenDeathMinutes > 0
            ? suddenDeathMinutes
            : null;

        // ClearTournamentContent removed any previous schedule, so every row here is new and has to
        // be tracked explicitly (see the add-migration skill's change-tracker note).
        foreach (var row in NewRoundScheduleRows)
        {
            if (!row.TryGetStartsAt(out var startsAt))
            {
                continue;
            }

            var scheduleEntry = new RoundScheduleEntry
            {
                TournamentId = tournament.Id,
                Side = row.Side,
                RoundNumber = row.RoundNumber,
                StartsAtLocal = startsAt
            };
            tournament.RoundSchedule.Add(scheduleEntry);
            _tournamentRepository.TrackNew(scheduleEntry);
        }

        var missingRatingCount = 0;
        if (NewTournamentFormat == TournamentFormat.RingGame)
        {
            // Rotation order is a draw (the entrant selection order), not a rating seed.
            _ringGameService.StartRingGame(tournament, NewRingGameType, NewRingBuyIn, NewRingFivePayout, NewRingNinePayout);
        }
        else if (NewTournamentFormat == TournamentFormat.ChipTournament)
        {
            // Ad-hoc "loser loses a life" play; no seeding or pairings. Starting chips are either
            // flat or, when skill ranges are on, per-player by rating - snapshotted onto each
            // entrant inside StartChipTournament.
            var rules = NewChipUsesSkillRanges
                ? NewChipRanges.Select(r => new ChipStartingRule { MinRating = r.MinRating, MaxRating = r.MaxRating, Chips = r.Chips }).ToList()
                : new List<ChipStartingRule>();
            _chipGameService.StartChipTournament(
                tournament,
                NewChipStartingChips,
                NewChipUsesSkillRanges ? NewChipRatingSystem : null,
                rules);
        }
        else if (NewTournamentFormat == TournamentFormat.ModifiedSingleElimination)
        {
            // Round 1 is a random draw, not a rating seed - the generator does its own draw.
            _bracketService.GenerateModifiedSingleElimination(tournament);
        }
        else
        {
            // Only these formats actually seed by the chosen rating system - stamp it on the
            // tournament so the bracket/entrants displays know which rating to show alongside
            // each entrant (see SeedingService.GetRatingDisplay). Left null for Ring Game, Chip
            // Tournament, and Modified Single Elimination, whose "Seed by rating" control is
            // hidden/inapplicable.
            tournament.SeedingRatingSystem = NewTournamentRatingSystem;

            if (!useTeams)
            {
                missingRatingCount = tournament.Entrants.Count(e => !SeedingService.HasRating(e, NewTournamentRatingSystem));
            }
            SeedingService.AssignSeeds(tournament.Entrants, NewTournamentRatingSystem);

            if (NewTournamentFormat == TournamentFormat.DoubleElimination)
            {
                _bracketService.GenerateDoubleElimination(tournament);
            }
            else if (NewTournamentFormat == TournamentFormat.RoundRobin)
            {
                _roundRobinService.GenerateSchedule(tournament);
            }
            else
            {
                _bracketService.GenerateSingleElimination(tournament);
            }
        }

        if (tournament.Bracket is not null)
        {
            _tournamentRepository.TrackNew(tournament.Bracket);
            foreach (var node in tournament.Bracket.Nodes)
            {
                _tournamentRepository.TrackNew(node);
            }
        }
        foreach (var match in tournament.Matches)
        {
            _tournamentRepository.TrackNew(match);
        }
        if (tournament.RingGame is not null)
        {
            _tournamentRepository.TrackNew(tournament.RingGame);
            foreach (var entry in tournament.RingGame.LedgerEntries)
            {
                _tournamentRepository.TrackNew(entry);
            }
        }
        if (tournament.ChipGame is not null)
        {
            _tournamentRepository.TrackNew(tournament.ChipGame);
            foreach (var rule in tournament.ChipGame.StartingRules)
            {
                _tournamentRepository.TrackNew(rule);
            }
            foreach (var entry in tournament.ChipGame.Entries)
            {
                _tournamentRepository.TrackNew(entry);
            }
        }

        return missingRatingCount;
    }

    /// <summary>Wipes every owned child of a tournament (entrants, tables, matches, prize places,
    /// bracket+nodes, ring/chip detail+entries) so PopulateTournamentContent can rebuild it from
    /// scratch - the edit-in-place counterpart of a fresh Tournament having no children yet.</summary>
    private void ClearTournamentContent(Tournament tournament)
    {
        // Matches/ledger/chip entries hold a required (non-nullable) FK to TournamentEntrant -
        // clearing Entrants first would sever that relationship while EF still sees the
        // dependent row as live, which throws ("association... has been severed") even though
        // the dependent is *also* about to be deleted in this same batch. Removing every
        // dependent before touching Entrants avoids that entirely.
        if (tournament.Bracket is not null)
        {
            foreach (var node in tournament.Bracket.Nodes.ToList())
            {
                _tournamentRepository.TrackRemoved(node);
            }
            _tournamentRepository.TrackRemoved(tournament.Bracket);
            tournament.Bracket = null;
        }

        foreach (var match in tournament.Matches.ToList())
        {
            _tournamentRepository.TrackRemoved(match);
        }
        tournament.Matches.Clear();

        if (tournament.RingGame is not null)
        {
            foreach (var entry in tournament.RingGame.LedgerEntries.ToList())
            {
                _tournamentRepository.TrackRemoved(entry);
            }
            _tournamentRepository.TrackRemoved(tournament.RingGame);
            tournament.RingGame = null;
        }

        if (tournament.ChipGame is not null)
        {
            foreach (var entry in tournament.ChipGame.Entries.ToList())
            {
                _tournamentRepository.TrackRemoved(entry);
            }
            foreach (var rule in tournament.ChipGame.StartingRules.ToList())
            {
                _tournamentRepository.TrackRemoved(rule);
            }
            _tournamentRepository.TrackRemoved(tournament.ChipGame);
            tournament.ChipGame = null;
        }

        // Safe to clear now that every dependent referencing an Entrant is gone.
        foreach (var entrant in tournament.Entrants.ToList())
        {
            _tournamentRepository.TrackRemoved(entrant);
        }
        tournament.Entrants.Clear();

        foreach (var table in tournament.Tables.ToList())
        {
            _tournamentRepository.TrackRemoved(table);
        }
        tournament.Tables.Clear();

        foreach (var scheduleEntry in tournament.RoundSchedule.ToList())
        {
            _tournamentRepository.TrackRemoved(scheduleEntry);
        }
        tournament.RoundSchedule.Clear();

        foreach (var place in tournament.PrizePlaces.ToList())
        {
            _tournamentRepository.TrackRemoved(place);
        }
        tournament.PrizePlaces.Clear();
    }

    /// <summary>Clears the create/edit form back to its blank-create-form default, including
    /// dropping out of edit mode.</summary>
    private void ResetTournamentForm()
    {
        NewTournamentName = string.Empty;
        NewTournamentEventDateText = DateTime.Today.ToString("d", CultureInfo.CurrentCulture);
        SuddenDeathLimitText = string.Empty;
        RebuildRoundScheduleForm();
        NewEntryFee = 0m;
        NewHostFeePercentage = 0m;
        NewPayoutPlaceCount = 0;
        NewChipUsesSkillRanges = false;
        NewChipRanges.Clear();
        foreach (var candidate in EntrantCandidates)
        {
            candidate.IsSelected = false;
        }
        foreach (var candidate in TeamCandidates)
        {
            candidate.IsSelected = false;
        }
        _editingTournament = null;
        IsEditingExistingTournament = false;
    }

    /// <summary>Shared tail of both CreateTournamentAsync and SaveTournamentSettingsAsync: resets
    /// the form, reloads the tournament list, re-selects the tournament just built (which opens it
    /// on the Tournament tab), and asks the app to switch to that tab.</summary>
    private async Task FinishCreateOrSaveAsync(Tournament tournament)
    {
        ResetTournamentForm();
        await State.LoadTournamentsAsync();
        SelectedTournamentSummary = State.Tournaments.FirstOrDefault(t => t.Id == tournament.Id);
        TournamentReady?.Invoke();
    }

    /// <summary>
    /// Locks the finished tournament on the board: nothing about it can be written - no result, date,
    /// table or fee - until it is explicitly unlocked. Only a completed event can be locked, and the
    /// lock asks first, because it is meant to be a decision rather than a side effect.
    /// </summary>
    [RelayCommand]
    private async Task LockTournamentAsync()
    {
        var tournament = State.ActiveTournament;
        if (tournament is null || !CanLockActiveTournament)
        {
            return;
        }

        if (!_userConfirmation.Confirm(
                $"Lock \"{tournament.Name}\"?\n\nNo result, score, date or entry fee can be changed until you unlock it.",
                "Lock this tournament?"))
        {
            return;
        }

        tournament.IsLocked = true;
        tournament.LockedAtUtc = DateTime.UtcNow;
        await _tournamentRepository.SaveChangesAsync();

        State.RebuildRounds();
        RefreshTournamentLifecycleFlags();
        await RefreshTournamentSummaryAsync();

        StatusMessage = $"Locked '{tournament.Name}' - unlock it on this tab to make a correction.";
    }

    /// <summary>
    /// Removes the lock so a finished tournament can be corrected. Asks first: the lock exists to
    /// stop accidental edits, so lifting it is a deliberate act.
    /// </summary>
    [RelayCommand]
    private async Task UnlockTournamentAsync()
    {
        var tournament = State.ActiveTournament;
        if (tournament is null || !CanUnlockActiveTournament)
        {
            return;
        }

        if (!_userConfirmation.Confirm(
                $"Unlock \"{tournament.Name}\"?\n\nIts results and record can be changed again until it is locked.",
                "Unlock this tournament?"))
        {
            return;
        }

        tournament.IsLocked = false;
        tournament.LockedAtUtc = null;
        await _tournamentRepository.SaveChangesAsync();

        State.RebuildRounds();
        RefreshTournamentLifecycleFlags();
        await RefreshTournamentSummaryAsync();

        StatusMessage = $"Unlocked '{tournament.Name}' - correct the result, then lock it again.";
    }

    /// <summary>
    /// True when a write must be refused because the tournament on the board is locked; puts the
    /// reason on the status line. Every command that changes a result or a record asks this first.
    /// </summary>
    private bool RefuseEditWhileLocked()
    {
        if (State.ActiveTournament is not { IsLocked: true })
        {
            return false;
        }

        StatusMessage = "This tournament is locked. Unlock it on the Tournament tab to change a result or a record.";
        return true;
    }

    /// <summary>
    /// Archives the given tournament: it, its bracket and every result stay in the database exactly
    /// as they are, but the tournament drops out of the working list (it is only shown under the
    /// Archived filter). The caller confirms first. Clears the board if the archived tournament was
    /// the one loaded, since the Display and the bracket should not keep showing an event that was
    /// just put away - selecting it under Archived loads it straight back for viewing or export.
    /// </summary>
    public async Task ArchiveTournamentAsync(Tournament tournament)
    {
        var name = tournament.Name;
        var wasActive = State.ActiveTournament?.Id == tournament.Id;

        await _tournamentRepository.SetArchivedAsync(tournament.Id, true);

        if (wasActive)
        {
            await State.SelectTournamentAsync(null);
        }

        SelectedTournamentSummary = null;
        await State.LoadTournamentsAsync();
        StatusMessage = $"Archived tournament '{name}' - its results are kept. Pick Archived in the Status filter to see or restore it.";
    }

    /// <summary>
    /// Brings an archived tournament back into the working list by clearing the flag - no data is
    /// rebuilt or copied, so its bracket and results are the same rows they always were. Switches the
    /// list to All and re-selects it, since an Archived-filtered list would hide it the instant it is
    /// restored.
    /// </summary>
    public async Task RestoreTournamentAsync(Tournament tournament)
    {
        var name = tournament.Name;
        var id = tournament.Id;

        await _tournamentRepository.SetArchivedAsync(id, false);

        TournamentStatusFilter = StatusFilterAll;
        await State.LoadTournamentsAsync();
        SelectedTournamentSummary = State.Tournaments.FirstOrDefault(t => t.Id == id);
        StatusMessage = $"Restored tournament '{name}'.";
    }

    /// <summary>
    /// Creates next week's tournament from the selected one: the format, game, tables, entry fee,
    /// host cut, payout places, sudden-death limit and roster (plus a Ring Game's buy-ins or a Chip
    /// Tournament's starting chips and ranges) are copied, and a fresh bracket or schedule is drawn
    /// from the same field. Nothing played is copied - no matches, scores, results, entry money or
    /// published round starts - so the copy starts Not Started and can be adjusted with Edit
    /// Tournament. It is named "&lt;name&gt; (copy)" and opened, ready to work on.
    /// </summary>
    public async Task<Tournament?> DuplicateTournamentAsync(Tournament source)
    {
        var copy = new Tournament
        {
            Name = $"{source.Name} (copy)",
            GameType = source.GameType,
            Format = source.Format,
            UsesTeams = source.UsesTeams,
            SeedingRatingSystem = source.SeedingRatingSystem,
            EntryFee = source.EntryFee,
            HostFeePercentage = source.HostFeePercentage,
            SuddenDeathMinutes = source.SuddenDeathMinutes,
        };

        foreach (var place in source.PrizePlaces.OrderBy(p => p.Place))
        {
            copy.PrizePlaces.Add(new TournamentPrizePlace
            {
                TournamentId = copy.Id,
                Place = place.Place,
                Percentage = place.Percentage,
            });
        }

        foreach (var table in source.Tables)
        {
            copy.Tables.Add(new Table { TournamentId = copy.Id, Label = table.Label });
        }

        foreach (var entrant in source.Entrants)
        {
            copy.Entrants.Add(new TournamentEntrant
            {
                TournamentId = copy.Id,
                PlayerId = entrant.PlayerId,
                Player = entrant.Player,
                TeamId = entrant.TeamId,
                Team = entrant.Team,
            });
        }

        // The format's own setup is re-run from scratch, not copied: a bracket is regenerated from
        // the same field (seeds below keep last week's order where the format has a seeded board),
        // and the ring/chip details are started fresh with the same money/chip rules.
        if (source.Format == TournamentFormat.RingGame)
        {
            if (source.RingGame is { } ring)
            {
                _ringGameService.StartRingGame(copy, ring.GameType, ring.BuyInAmount, ring.FiveBallPayout, ring.NineBallPayout);
            }
        }
        else if (source.Format == TournamentFormat.ChipTournament)
        {
            var detail = source.ChipGame;
            var rules = detail?.StartingRules
                .OrderBy(r => r.Sequence)
                .Select(r => new ChipStartingRule
                {
                    MinRating = r.MinRating,
                    MaxRating = r.MaxRating,
                    Chips = r.Chips,
                    Sequence = r.Sequence,
                })
                .ToList() ?? new List<ChipStartingRule>();
            _chipGameService.StartChipTournament(copy, detail?.StartingChips ?? 1, detail?.ChipRatingSystem, rules);
        }
        else if (source.Format == TournamentFormat.ModifiedSingleElimination)
        {
            // The APA format draws its own pods at random, so the copy gets a fresh draw.
            _bracketService.GenerateModifiedSingleElimination(copy);
        }
        else
        {
            foreach (var (from, to) in source.Entrants.Zip(copy.Entrants))
            {
                to.SeedNumber = from.SeedNumber;
            }

            if (copy.Entrants.Any(e => e.SeedNumber is null))
            {
                // A source whose seeds were never recorded (a very old tournament) still needs a
                // field order the generator can lay out.
                SeedingService.AssignSeeds(copy.Entrants, source.SeedingRatingSystem ?? RatingSystem.Fargo);
            }

            if (source.Format == TournamentFormat.DoubleElimination)
            {
                _bracketService.GenerateDoubleElimination(copy);
            }
            else if (source.Format == TournamentFormat.RoundRobin)
            {
                _roundRobinService.GenerateSchedule(copy);
            }
            else
            {
                _bracketService.GenerateSingleElimination(copy);
            }
        }

        // AddAsync saves the new graph (every entity here is fresh, so EF tracks it as Added).
        await _tournamentRepository.AddAsync(copy);

        await State.LoadTournamentsAsync();
        SelectedTournamentSummary = State.Tournaments.FirstOrDefault(t => t.Id == copy.Id);
        StatusMessage = $"Duplicated '{source.Name}' as '{copy.Name}' - setup and roster copied, no matches or results.";
        return copy;
    }

    /// <summary>
    /// Permanently deletes the given tournament and all of its data. The caller (the Tournament
    /// tab) is responsible for confirming with the user first. Clears the active/selected
    /// tournament if it was the one removed, then refreshes the picker list.
    /// </summary>
    public async Task DeleteTournamentAsync(Tournament tournament)
    {
        var name = tournament.Name;
        var wasActive = State.ActiveTournament?.Id == tournament.Id;

        await _tournamentRepository.DeleteAsync(tournament.Id);

        if (wasActive)
        {
            // Tears down the bracket/tables/standings bound to the now-deleted tournament.
            await State.SelectTournamentAsync(null);
        }

        SelectedTournamentSummary = null;
        await State.LoadTournamentsAsync();
        StatusMessage = $"Deleted tournament '{name}'.";
    }

    [RelayCommand]
    private async Task StartMatchAsync(MatchRowViewModel? row)
    {
        if (row is null || State.ActiveTournament is null)
        {
            return;
        }

        if (!row.IsStartable)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        var tournament = State.ActiveTournament;
        var match = row.Match!; // IsStartable guarantees a materialized Match.

        // A withdrawn entrant has no match to play; their remaining matches are recorded as forfeits as
        // soon as they withdraw, so reaching here means the board holds a stale box (a reload would fix
        // it). Refusing is what keeps a walkover from being started as though it were a match.
        var withdrawnEntrant = tournament.Entrants.FirstOrDefault(e => e.IsWithdrawn
            && (e.Id == match.Player1EntrantId || e.Id == match.Player2EntrantId));
        if (withdrawnEntrant is not null)
        {
            StatusMessage = $"{withdrawnEntrant.DisplayName} has withdrawn - this match is a forfeit, not a match to start.";
            return;
        }

        if (tournament.Format != TournamentFormat.RingGame && tournament.Tables.Count == 0)
        {
            StatusMessage = "Add at least one table before starting matches.";
            return;
        }

        if (match.TableId is null)
        {
            StatusMessage = "Assign a table before starting this match.";
            return;
        }

        // The same rule the picker's list is built from (see TableAssignmentService): a table is
        // held by any unfinished match, not only one already being played. A pick made before the
        // round started therefore blocks Start too - otherwise a duplicate pick left on the board
        // would put two matches on one table the moment the second one was started.
        var tableHolder = TableAssignmentService.FindHolder(tournament, match.TableId.Value, match.Id);
        if (tableHolder is not null)
        {
            var tableLabel = tournament.Tables.FirstOrDefault(t => t.Id == match.TableId)?.Label ?? "That table";
            StatusMessage = tableHolder.Status == MatchStatus.InProgress
                ? $"{tableLabel} is already in use by another match."
                : $"{tableLabel} is already picked for {DescribeMatchPlayers(tournament, tableHolder)} - clear that pick or pick another table there before starting this match.";
            return;
        }

        // The tournament sits at NotStarted (see BracketGenerationService/RoundRobinSchedulingService)
        // until its very first match actually starts - that's also the point past which reshuffling
        // the bracket and editing the tournament's settings are no longer allowed.
        if (tournament.Status == TournamentStatus.NotStarted)
        {
            tournament.Status = TournamentStatus.InProgress;
        }

        match.Status = MatchStatus.InProgress;
        match.StartedAtUtc = DateTime.UtcNow;
        // Persists match.TableId along with the status change - the table picker no longer
        // needs its own explicit "Save Table Assignments" step.
        await _tournamentRepository.SaveChangesAsync();
        State.RebuildRounds();
        RefreshTournamentLifecycleFlags();
        await RefreshTournamentSummaryAsync();
    }

    /// <summary>
    /// Releases a table picked before the round started. The picker's own list has no blank entry -
    /// the table the box holds is what its ComboBox is showing - so without this a mistaken pick
    /// could only be swapped for another table, never given up, and that table stayed held out of
    /// every other box until the match finished. A running match moves table with its own picker
    /// instead, so this is limited to a Scheduled match.
    /// </summary>
    [RelayCommand]
    private async Task ClearTableAssignmentAsync(MatchRowViewModel? row)
    {
        if (row?.Match is null || State.ActiveTournament is null || row.Match.Status != MatchStatus.Scheduled)
        {
            return;
        }

        var label = row.Match.TableId is { } tableId
            ? State.ActiveTournament.Tables.FirstOrDefault(t => t.Id == tableId)?.Label
            : null;
        row.SelectedTableId = null; // writes the match and tells the service to save and refresh
        await State.TableAssignmentSave;

        StatusMessage = label is null
            ? "No table is assigned to that match."
            : $"{label} cleared - it is available to every match again.";
    }

    /// <summary>
    /// Withdraws one entrant: their remaining matches are recorded as forfeits to the opponent, so the
    /// bracket advances and the standings stay true without anyone typing a score nobody played. The
    /// entrant keeps their place in the field and their entry fee - only their matches are settled.
    /// </summary>
    [RelayCommand]
    private async Task WithdrawEntrantAsync(EntrantRosterRowViewModel? row)
    {
        if (row is null || State.ActiveTournament is not { } tournament)
        {
            return;
        }

        var pending = tournament.Matches.Count(m => m.Status != MatchStatus.Completed
            && m.Player2EntrantId is not null
            && (m.Player1EntrantId == row.Entrant.Id || m.Player2EntrantId == row.Entrant.Id));
        var question = pending == 0
            ? $"Withdraw {row.DisplayName}? They have no matches left to play, so nothing is forfeited."
            : $"Withdraw {row.DisplayName}? Their {pending} unfinished match{(pending == 1 ? string.Empty : "es")} will be recorded as forfeits and their opponents will advance.";
        if (!_userConfirmation.Confirm(question + "\n\nTheir entry fee stays in the prize pool.", "Withdraw this entrant?"))
        {
            return;
        }

        try
        {
            var outcome = EntrantWithdrawalService.Withdraw(tournament, row.Entrant.Id, _bracketService);
            TrackWithdrawalOutcome(outcome);
            await _tournamentRepository.SaveChangesAsync();

            State.RebuildRounds();
            RefreshTournamentLifecycleFlags();
            await RefreshTournamentSummaryAsync();

            StatusMessage = outcome.Forfeited.Count == 0
                ? $"{row.DisplayName} withdrawn - they had no unfinished matches."
                : $"{row.DisplayName} withdrawn - {outcome.Forfeited.Count} match{(outcome.Forfeited.Count == 1 ? string.Empty : "es")} recorded as forfeit{(outcome.Forfeited.Count == 1 ? string.Empty : "s")}.";
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// Puts a withdrawn entrant back in the field. Matches already recorded as forfeits stay recorded -
    /// reopening one (its box's Reopen) is what puts it back on a table - so this is the undo for a
    /// mistaken withdrawal, not a rewind of the results it produced.
    /// </summary>
    [RelayCommand]
    private async Task ReinstateEntrantAsync(EntrantRosterRowViewModel? row)
    {
        if (row is null || State.ActiveTournament is not { } tournament)
        {
            return;
        }

        try
        {
            EntrantWithdrawalService.Reinstate(tournament, row.Entrant.Id);
            await _tournamentRepository.SaveChangesAsync();

            State.RebuildRounds();
            RefreshTournamentLifecycleFlags();
            await RefreshTournamentSummaryAsync();

            StatusMessage = $"{row.DisplayName} is back in the field. Matches already forfeited stay recorded - reopen one to put it back on the board.";
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    /// <summary>Persists the entities a withdrawal created or discarded (a bracket can materialize an
    /// opponent's next match while a walkover is being recorded).</summary>
    private void TrackWithdrawalOutcome(WithdrawalOutcome outcome)
    {
        foreach (var match in outcome.NewMatches)
        {
            _tournamentRepository.TrackNew(match);
        }

        foreach (var node in outcome.NewNodes)
        {
            _tournamentRepository.TrackNew(node);
        }

        foreach (var match in outcome.RemovedMatches)
        {
            _tournamentRepository.TrackRemoved(match);
        }

        foreach (var node in outcome.RemovedNodes)
        {
            _tournamentRepository.TrackRemoved(node);
        }
    }

    [RelayCommand]
    private async Task FinishMatchAsync(MatchRowViewModel? row)
    {
        if (row is null || State.ActiveTournament is null)
        {
            return;
        }

        if (row.Match is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        var tournament = State.ActiveTournament;
        var match = row.Match;
        if (match.Player1Score is null || match.Player2Score is null)
        {
            StatusMessage = "Enter both scores before finishing.";
            return;
        }

        // A wrong result advances through every later round and decides who gets paid, so the two
        // scores are checked before they become one: impossible scores are refused, and a score far
        // above the game's range is confirmed rather than silently accepted as a typo.
        if (MatchScoreGuard.Validate(match.Player1Score.Value, match.Player2Score.Value) is { } scoreError)
        {
            StatusMessage = scoreError;
            return;
        }

        if (MatchScoreGuard.DescribeUnusual(tournament.GameType, match.Player1Score.Value, match.Player2Score.Value) is { } unusual
            && !_userConfirmation.Confirm(unusual, "Record this score?"))
        {
            return;
        }

        try
        {
            var outcome = _bracketService.ApplyMatchResult(tournament, match, match.Player1Score.Value, match.Player2Score.Value);
            foreach (var newMatch in outcome.NewMatches)
            {
                _tournamentRepository.TrackNew(newMatch);
            }

            // A Grand Final decider comes with a brand-new bracket node; it has to be registered as
            // new explicitly too, or EF treats it as an existing row and updates nothing.
            foreach (var newNode in outcome.NewNodes)
            {
                _tournamentRepository.TrackNew(newNode);
            }

            // A withdrawn entrant's next match only materializes when this result fills its other slot -
            // settle that walkover now, so the board never offers a match nobody can play.
            TrackWithdrawalOutcome(EntrantWithdrawalService.ForfeitOutstanding(tournament, _bracketService));

            // Only a corrected score that changes the winner discards later matches; a typo fix that
            // keeps the winner comes back with nothing here and every later result stands.
            foreach (var removedMatch in outcome.RemovedMatches)
            {
                _tournamentRepository.TrackRemoved(removedMatch);
            }

            foreach (var removedNode in outcome.RemovedNodes)
            {
                _tournamentRepository.TrackRemoved(removedNode);
            }

            // Safe to require every match to be Completed here: round robin schedules exactly one
            // match per paid pairing and never materializes a bye (RoundRobinSchedulingService skips
            // the odd-count ghost slot), so unlike the bracket formats no auto-completed match can
            // exist in this collection (see ComputeCanAddEntrant, which has to exclude byes).
            if (tournament.Format == TournamentFormat.RoundRobin && tournament.Matches.All(m => m.Status == MatchStatus.Completed))
            {
                tournament.Status = TournamentStatus.Completed;
            }

            await _tournamentRepository.SaveChangesAsync();

            // Fix up navigation properties on newly-materialized matches in-memory instead of
            // reloading the whole tournament: RecordMatchResult only sets
            // Player1EntrantId/Player2EntrantId on a new Match, not the Player1Entrant/
            // Player2Entrant navigation MatchRowViewModel reads names from. tournament.Entrants
            // is always fully loaded (see TournamentStateService.RebuildRounds), so this is a
            // cheap in-memory lookup - no need for GetByIdAsync's six-way Include() reload, which
            // multiplies out into a huge duplicated-row result set and blocks the UI thread.
            var entrantsById = tournament.Entrants.ToDictionary(e => e.Id);
            foreach (var newMatch in outcome.NewMatches)
            {
                newMatch.Player1Entrant = entrantsById.GetValueOrDefault(newMatch.Player1EntrantId);
                if (newMatch.Player2EntrantId is { } player2EntrantId)
                {
                    newMatch.Player2Entrant = entrantsById.GetValueOrDefault(player2EntrantId);
                }
            }

            State.RebuildRounds();
            await RefreshTournamentSummaryAsync();

            if (outcome.RemovedMatches.Count > 0)
            {
                StatusMessage = DescribeChangedResult(tournament, outcome);
            }
            else if (tournament.Status == TournamentStatus.Completed)
            {
                StatusMessage = $"{ChampionName(tournament, match)} wins the tournament!";
            }
            else
            {
                StatusMessage = "Result recorded.";
            }
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// The champion's name for the "... wins the tournament!" status line, read from the same
    /// placement list the Final Results panel shows. That matters for a corrected Double Elimination
    /// Grand Final: keeping the losers-side champion as its winner keeps the decider it had already
    /// created, and the decider - not the Grand Final - is what decided the event, so naming this
    /// match's winner would name the runner-up. Round Robin reads its standings; a format with no
    /// placement list falls back to the winner of the match just finished.
    /// </summary>
    private static string ChampionName(Tournament tournament, Match match)
    {
        if (tournament.Format == TournamentFormat.RoundRobin)
        {
            return RoundRobinStandingsService.ComputeStandings(tournament).FirstOrDefault()?.Entrant.DisplayName
                ?? "Unknown entrant";
        }

        var champion = PrizePayoutService.ComputeFinalResults(tournament)
            .FirstOrDefault(row => row.PlaceRangeStart == 1)?.Entrant.DisplayName;

        return champion
            ?? tournament.Entrants.FirstOrDefault(e => e.Id == match.WinnerEntrantId)?.DisplayName
            ?? "Unknown entrant";
    }

    /// <summary>
    /// Reopens a completed match so its score can be corrected. Nothing is discarded here: the
    /// correction is applied when the director clicks Finish, and if it keeps the winner every later
    /// match stands. Only a changed winner clears the later matches that depended on the result (they're
    /// re-created - Scheduled, with the corrected entrants - as it propagates).
    /// </summary>
    [RelayCommand]
    private async Task ReopenMatchAsync(MatchRowViewModel? row)
    {
        if (row?.Match is null || State.ActiveTournament is null)
        {
            return;
        }

        var tournament = State.ActiveTournament;

        // Saving a different winner would stop a match that is on a table mid-rack, so the director is
        // asked first (naming it by table and players). Declining leaves everything as it was.
        var warning = DescribeReopenInterruptions(row);
        if (warning is not null
            && !_userConfirmation.Confirm(warning + "\n\nReopen this match anyway?", "Correct a finished match?"))
        {
            return;
        }

        try
        {
            _bracketService.ReopenMatch(tournament, row.Match);

            // A finished match frees its table, so the table it played on may have been picked for
            // another match in the meantime. Reopening puts this match back on the board, where it
            // would hold that table again - two unfinished matches on one table. The stale pick is
            // released instead; the box comes back unassigned and its own picker can give it a table.
            var releasedTable = row.Match.TableId is { } reopenedTableId
                ? TableAssignmentService.FindHolder(tournament, reopenedTableId, row.Match.Id)
                : null;
            if (releasedTable is not null)
            {
                row.Match.TableId = null;
            }

            await _tournamentRepository.SaveChangesAsync();

            State.RebuildRounds();
            RefreshTournamentLifecycleFlags();
            await RefreshTournamentSummaryAsync();

            StatusMessage = warning is null
                ? "Match reopened - correct the scores, then click Finish."
                : "Match reopened - correct the scores, then click Finish. Later matches are only affected if the corrected score changes the winner.";
            if (releasedTable is not null)
            {
                StatusMessage += " Its table was already picked for another match, so it is back without one - pick a table if it goes back on a table.";
            }
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// The warning to show before reopening <paramref name="row"/>'s match, or null when nothing
    /// downstream of it is being played right now. <see cref="ReopenMatchAsync"/> asks this before
    /// discarding anything, so the director decides whether to stop a match that is on a table
    /// mid-rack, naming it by table and players. Pure query: nothing is changed.
    /// </summary>
    public string? DescribeReopenInterruptions(MatchRowViewModel? row)
    {
        if (row?.Match is null || State.ActiveTournament is null)
        {
            return null;
        }

        var tournament = State.ActiveTournament;
        var inProgress = _bracketService.DependentMatches(tournament, row.Match)
            .Where(m => m.Status == MatchStatus.InProgress)
            .ToList();
        if (inProgress.Count == 0)
        {
            return null;
        }

        var descriptions = inProgress.Select(m => DescribeInterruptedMatch(tournament, m)).ToList();
        return descriptions.Count == 1
            ? $"The match in progress ({descriptions[0]}) depends on this result. If the corrected score changes the winner it will be stopped and have to be started again; correcting the score without changing the winner leaves it - and every later match - as it is."
            : $"{descriptions.Count} matches are in progress ({string.Join("; ", descriptions)}) and depend on this result. If the corrected score changes the winner they will be stopped and have to be started again; correcting the score without changing the winner leaves them - and every later match - as they are.";
    }

    /// <summary>
    /// The status line after a corrected score changed the winner. A later match that was actually
    /// being played when it got cleared is called out by table and players: that match is stopped
    /// mid-rack, so the director has to know to start it again rather than find an empty table with no
    /// explanation.
    /// </summary>
    private static string DescribeChangedResult(Tournament tournament, MatchRecordResult result)
    {
        var message = "Result recorded.";
        if (result.RemovedMatches.Count == 0)
        {
            return message;
        }

        message += result.RemovedMatches.Count == 1
            ? " 1 later match that depended on it was cleared"
            : $" {result.RemovedMatches.Count} later matches that depended on it were cleared";

        var interrupted = result.InterruptedMatches;
        if (interrupted.Count > 0)
        {
            var descriptions = interrupted.Select(m => DescribeInterruptedMatch(tournament, m)).ToList();
            message += descriptions.Count == 1
                ? $" - including the match in progress ({descriptions[0]}), which has been stopped"
                : $" - including {descriptions.Count} matches that were in progress ({string.Join("; ", descriptions)}), which have been stopped";
        }

        return message + ". They are re-created as the bracket advances.";
    }

    /// <summary>"Table 2: Ann Lee vs Ben Baker", or just the players when the match had no table.</summary>
    private static string DescribeInterruptedMatch(Tournament tournament, Match match)
    {
        var table = tournament.Tables.FirstOrDefault(t => t.Id == match.TableId)?.Label;
        var players = DescribeMatchPlayers(tournament, match);
        return table is null ? players : $"{table}: {players}";
    }

    /// <summary>"Ann Lee vs Ben Baker" - for a message that already names the table.</summary>
    private static string DescribeMatchPlayers(Tournament tournament, Match match)
    {
        var player1 = tournament.Entrants.FirstOrDefault(e => e.Id == match.Player1EntrantId)?.DisplayName ?? "TBD";
        var player2 = match.Player2EntrantId is { } player2Id
            ? tournament.Entrants.FirstOrDefault(e => e.Id == player2Id)?.DisplayName ?? "TBD"
            : "BYE";
        return $"{player1} vs {player2}";
    }

    [RelayCommand]
    private async Task AddTableAsync()
    {
        if (State.ActiveTournament is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        var table = new Table { TournamentId = State.ActiveTournament.Id, Label = $"Table {State.Tables.Count + 1}" };
        State.ActiveTournament.Tables.Add(table);
        State.Tables.Add(table);
        _tournamentRepository.TrackNew(table);
        await _tournamentRepository.SaveChangesAsync();
        State.RebuildRounds();
    }

    [RelayCommand]
    private Task RecordFiveBallAsync() => RecordMoneyBallAsync(RingMoneyBall.Five);

    [RelayCommand]
    private Task RecordNineBallAsync() => RecordMoneyBallAsync(RingMoneyBall.Nine);

    private async Task RecordMoneyBallAsync(RingMoneyBall ball)
    {
        var tournament = State.ActiveTournament;
        var shooterId = tournament?.RingGame?.CurrentShooterEntrantId;
        if (tournament is null || shooterId is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        try
        {
            var entry = _ringGameService.RecordMoneyBall(tournament, shooterId.Value, ball);
            _tournamentRepository.TrackNew(entry);
            await _tournamentRepository.SaveChangesAsync();
            State.RebuildRounds();
            var who = tournament.Entrants.FirstOrDefault(e => e.Id == shooterId)?.Player?.FullName ?? "Player";
            var made = ball == RingMoneyBall.Nine ? "9" : "5";
            var requested = ball == RingMoneyBall.Nine
                ? tournament.RingGame!.NineBallPayout
                : tournament.RingGame!.FiveBallPayout;
            StatusMessage = entry.Amount < requested
                ? $"{who} made the {made}. The pot only had {entry.Amount.ToString("C2")} left, so that payout was capped and the game is over."
                : $"{who} made the {made}.";
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task AdvanceShooterAsync()
    {
        var tournament = State.ActiveTournament;
        if (tournament?.RingGame is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        try
        {
            _ringGameService.AdvanceShooter(tournament);
            await _tournamentRepository.SaveChangesAsync();
            State.RebuildRounds();
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task CashOutAsync(RingSeatViewModel? seat)
    {
        var tournament = State.ActiveTournament;
        if (seat is null || tournament?.RingGame is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        try
        {
            var entry = _ringGameService.CashOut(tournament, seat.EntrantId);
            _tournamentRepository.TrackNew(entry);
            await _tournamentRepository.SaveChangesAsync();
            State.RebuildRounds();
            await RefreshTournamentSummaryAsync();

            if (tournament.Status == TournamentStatus.Completed)
            {
                var winner = RingGameService.ComputeStandings(tournament).FirstOrDefault()?.Entrant.Player?.FullName ?? "Unknown player";
                StatusMessage = $"Ring game over - {winner} finishes on top!";
            }
            else
            {
                StatusMessage = $"{seat.PlayerName} cashed out at {seat.NetDisplay}.";
            }
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task RecordChipTableGameAsync(ChipGameOutcome? outcome)
    {
        var tournament = State.ActiveTournament;
        if (outcome is null || tournament?.ChipGame is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        try
        {
            var loserName = tournament.Entrants.FirstOrDefault(e => e.Id == outcome.LoserId)?.Player?.FullName ?? "Player";
            var entry = _chipGameService.RecordGame(tournament, outcome.TableId, outcome.WinnerId, outcome.LoserId);
            _tournamentRepository.TrackNew(entry);
            await _tournamentRepository.SaveChangesAsync();

            State.RebuildRounds();
            await RefreshTournamentSummaryAsync();

            if (tournament.Status == TournamentStatus.Completed)
            {
                var champion = ChipGameService.ComputeStandings(tournament).FirstOrDefault(r => r.Place == 1)?.Entrant.Player?.FullName ?? "Unknown player";
                StatusMessage = $"Chip tournament over - {champion} wins!";
            }
            else
            {
                StatusMessage = $"{loserName} loses a chip.";
            }
        }
        catch (InvalidOperationException ex)
        {
            // Most likely a stale board (seating changed between render and click) - refresh so
            // the buttons the operator sees next reflect reality instead of failing again.
            State.RebuildRounds();
            StatusMessage = ex.Message;
        }
    }

    /// <summary>Tournament-director action: add or remove a chip from one player mid-tournament (a
    /// penalty or a bought chip). Persists the per-entrant adjustment and rebuilds the board/
    /// standings; the Core service enforces that a player can't be taken below zero.</summary>
    [RelayCommand]
    private async Task AdjustChipsAsync(ChipAdjustmentRequest? request)
    {
        var tournament = State.ActiveTournament;
        if (request is null || tournament?.ChipGame is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        try
        {
            var name = tournament.Entrants.FirstOrDefault(e => e.Id == request.EntrantId)?.Player?.FullName ?? "Player";
            _chipGameService.AdjustChips(tournament, request.EntrantId, request.Delta);
            await _tournamentRepository.SaveChangesAsync();

            State.RebuildRounds();
            await RefreshTournamentSummaryAsync();

            if (tournament.Status == TournamentStatus.Completed)
            {
                var champion = ChipGameService.ComputeStandings(tournament).FirstOrDefault(r => r.Place == 1)?.Entrant.Player?.FullName ?? "Unknown player";
                StatusMessage = $"Chip tournament over - {champion} wins!";
            }
            else
            {
                var count = Math.Abs(request.Delta);
                StatusMessage = request.Delta > 0
                    ? $"Added {count} chip{(count == 1 ? "" : "s")} to {name}."
                    : $"Removed {count} chip{(count == 1 ? "" : "s")} from {name}.";
            }
        }
        catch (InvalidOperationException ex)
        {
            State.RebuildRounds();
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task ShuffleAndSeatPlayersAsync()
    {
        var tournament = State.ActiveTournament;
        if (tournament?.ChipGame is null)
        {
            return;
        }

        if (RefuseEditWhileLocked())
        {
            return;
        }

        try
        {
            _chipGameService.ShuffleAndSeatPlayers(tournament);
            await _tournamentRepository.SaveChangesAsync();
            State.RebuildRounds();
            StatusMessage = "Players shuffled and seated at tables.";
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
    }
}
