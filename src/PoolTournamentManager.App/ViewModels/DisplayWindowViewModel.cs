using System.ComponentModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// Read-only by construction with respect to tournament data: this ViewModel exposes no ICommand
/// mutators that change tournament state, only projections over the shared
/// TournamentStateService. The bracket zoom commands are the one exception - they only affect
/// this window's own local display scale, never anything persisted or shared.
/// </summary>
public partial class DisplayWindowViewModel : ObservableObject
{
    /// <summary>The wall clock the live-round countdown reads. A delegate rather than DateTime.Now at
    /// each call site so a test can move the clock without waiting for it.</summary>
    private readonly Func<DateTime> _now;

    /// <summary>The live round, its countdown and the sudden-death flags, shared with the Tournament
    /// tab so both screens count down the same round on the same clock (see LiveRoundMonitor).</summary>
    public LiveRoundMonitor Live { get; }

    private const double MinBracketZoom = 0.15;
    private const double MaxBracketZoom = 2.0;
    private const double BracketZoomStep = 0.1;

    public TournamentStateService State { get; }

    public DisplayWindowViewModel(TournamentStateService state) : this(state, () => DateTime.Now)
    {
    }

    public DisplayWindowViewModel(TournamentStateService state, Func<DateTime> now)
    {
        State = state;
        _now = now;
        Live = new LiveRoundMonitor(_now);
        Live.PropertyChanged += (_, e) => OnPropertyChanged(e.PropertyName);
        State.PropertyChanged += OnStateChanged;
        // A published start is not part of State.Rounds, so a moved round has to ask for the re-read
        // explicitly; otherwise this window keeps announcing the old sudden-death times.
        State.RoundScheduleChanged += (_, _) => RebuildBracket();
        RebuildBracket();
    }

    /// <summary>Starts the countdown ticking. Called when the Display window opens, so a view model
    /// built (and thrown away) without a window - a test, or the DI container's temporary instance -
    /// never leaves a timer running.</summary>
    public void StartLiveRoundClock() => Live.Start();

    /// <summary>Stops the countdown when the Display window closes.</summary>
    public void StopLiveRoundClock() => Live.Stop();

    /// <summary>Scale factor applied to the bracket tree via a LayoutTransform. 1.0 = actual size.</summary>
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
    /// view measures off the rendered element rather than a precomputed layout.</summary>
    public void FitToViewport(double contentWidth, double contentHeight, double viewportWidth, double viewportHeight)
    {
        if (contentWidth <= 0 || contentHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        var scale = Math.Min(viewportWidth / contentWidth, viewportHeight / contentHeight);
        BracketZoom = Math.Clamp(Math.Round(scale, 2), MinBracketZoom, MaxBracketZoom);
    }

    private void OnStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TournamentStateService.ActiveTournament)
            or nameof(TournamentStateService.Tables)
            or nameof(TournamentStateService.Rounds))
        {
            OnPropertyChanged(nameof(TableAssignments));
            RebuildBracket();
        }
    }

    /// <summary>The positioned bracket tree for elimination formats (empty otherwise).</summary>
    public BracketLayout Bracket { get; private set; } = new();

    private Guid? _tracedNodeId;

    /// <summary>
    /// Traces one match's path on the board - the matches that fed it, the winner's progression and
    /// the loser's drop - and dims everything else; the same match again clears it, and a null node
    /// (a click on empty canvas) clears it too.
    /// </summary>
    public void SelectMatch(Guid? nodeId)
    {
        _tracedNodeId = nodeId is not null && nodeId == _tracedNodeId ? null : nodeId;
        Bracket.Trace(_tracedNodeId);
        _tracedNodeId = Bracket.TracedNodeId;
    }

    /// <summary>True while a tournament is open. Gates the "Now Playing" section so the Display
    /// window falls back to a clean empty state (just the "No tournament selected" header) when
    /// nothing is selected or the tournament it was showing has just been deleted - otherwise the
    /// "Now Playing" heading lingers over an empty body.</summary>
    public bool HasActiveTournament { get; private set; }

    /// <summary>True when the active tournament is a single/double-elimination bracket.</summary>
    public bool IsEliminationBracket { get; private set; }

    /// <summary>True for round-robin, which falls back to the simple round-column list.</summary>
    public bool ShowFlatRounds { get; private set; }

    /// <summary>The zoom controls apply to both the elimination bracket and the round-robin round
    /// columns (both scale via a LayoutTransform bound to <see cref="BracketZoom"/>); hidden for the
    /// ring/chip boards, which have no scaled canvas.</summary>
    public bool ShowZoomControls => IsEliminationBracket || ShowFlatRounds;

    /// <summary>
    /// True while the board shows only the matches still to play - the ones on a table now and the ones
    /// not started yet - with every finished match hidden. The remaining boxes keep the places they
    /// hold on the full bracket, so the to-play view is still the same board with the played part taken
    /// out. Mirrors TournamentViewModel.HideCompletedMatches so both windows offer the same view.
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
    /// Which part of the board is on screen. Mirrors TournamentViewModel.SelectedBracketView.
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

    /// <summary>Which faded ball watermark (see the Grid behind the bracket in DisplayWindow.xaml)
    /// matches the active tournament's game - only one of these three is ever true at a time.</summary>
    public bool IsEightBallGame { get; private set; }
    public bool IsNineBallGame { get; private set; }
    public bool IsTenBallGame { get; private set; }

    private const double DisplayBoxWidth = 232;
    private const double DisplayBoxHeight = 64; // the layout builder's two-line default

    // Modified Single Elimination's read-only card also carries the "Loser to ..." helper line, so
    // its box is taller and the line can never be clipped.
    private const double DisplayBoxHeightWithLoserLine = 84;

    private void RebuildBracket()
    {
        var format = State.ActiveTournament?.Format;
        HasActiveTournament = State.ActiveTournament is not null;
        IsEliminationBracket = format is TournamentFormat.SingleElimination or TournamentFormat.DoubleElimination
            or TournamentFormat.ModifiedSingleElimination;
        ShowFlatRounds = format is TournamentFormat.RoundRobin;
        Bracket = IsEliminationBracket
            ? BracketLayoutBuilder.Build(
                State.Rounds,
                DisplayBoxWidth,
                format == TournamentFormat.ModifiedSingleElimination
                    ? DisplayBoxHeightWithLoserLine
                    : DisplayBoxHeight)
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

        // The official round schedule: one start per printed round, with the round's sudden-death
        // time derived from the tournament's normal time limit (see RoundScheduleService). Rebuilt
        // with the board on every tournament change, so the Display board and the operators' board agree.
        RoundSchedule = State.ActiveTournament is { } scheduled
            ? RoundScheduleService.StagesFor(scheduled.Format)
                .Select(stage => new RoundScheduleSummary(
                    stage.Title,
                    RoundScheduleService.FindFor(scheduled.RoundSchedule, stage.Side, stage.RoundNumber)?.StartsAtLocal,
                    scheduled.SuddenDeathMinutes))
                .ToList()
            : Array.Empty<RoundScheduleSummary>();

        var gameType = State.ActiveTournament?.GameType;
        IsEightBallGame = gameType == GameType.EightBall;
        IsNineBallGame = gameType == GameType.NineBall;
        IsTenBallGame = gameType == GameType.TenBall;

        OnPropertyChanged(nameof(Bracket));
        OnPropertyChanged(nameof(RoundSchedule));
        OnPropertyChanged(nameof(HasActiveTournament));
        OnPropertyChanged(nameof(HasRoundSchedule));
        OnPropertyChanged(nameof(IsEliminationBracket));
        OnPropertyChanged(nameof(ShowFlatRounds));
        OnPropertyChanged(nameof(ShowZoomControls));
        OnPropertyChanged(nameof(IsEightBallGame));
        OnPropertyChanged(nameof(IsNineBallGame));
        OnPropertyChanged(nameof(IsTenBallGame));
        OnPropertyChanged(nameof(BracketViewOptions));
        OnPropertyChanged(nameof(ShowBracketViewPicker));

        // The live round is a property of the rebuilt board - which stage it has reached, and which
        // of that stage's boxes are still outstanding - so it is worked out here, once the board's
        // final shape (band view, unfinished-only, trace) is settled.
        RefreshLiveRound();

        // The room's "who's next": a property of the same rounds, so it is re-read with every board
        // rebuild - a start, a finish or a table pick all change it.
        RebuildNextUp();
    }

    private const int NextUpLimit = 6;

    /// <summary>
    /// The matches ready to be called, in the order the board plays them: both players known, nothing
    /// played, and not already on a table. On a numbered (modified) board that order is the printed
    /// match number; every other format keeps the board's own round-then-position order. Capped at
    /// <see cref="NextUpLimit"/> cards for the projector, with <see cref="NextUpMoreLine"/> saying how
    /// many more are waiting.
    /// </summary>
    public IReadOnlyList<NextUpRowViewModel> NextUp { get; private set; } = Array.Empty<NextUpRowViewModel>();

    /// <summary>How many matches are ready in total - the strip shows at most <see cref="NextUpLimit"/>.</summary>
    public int NextUpCount { get; private set; }

    public bool HasNextUp => NextUp.Count > 0;

    /// <summary>"and 4 more waiting" when the board has more ready matches than the strip shows.</summary>
    public string NextUpMoreLine { get; private set; } = string.Empty;

    public bool HasNextUpMore => NextUpMoreLine.Length > 0;

    private void RebuildNextUp()
    {
        var ready = new List<NextUpRowViewModel>();
        if ((IsEliminationBracket || ShowFlatRounds) && State.ActiveTournament is not null)
        {
            foreach (var round in State.Rounds)
            {
                foreach (var row in round.Matches)
                {
                    // A placeholder box (a later round whose players haven't arrived) has no Match
                    // to start, and IsStartable already excludes a byed or already-started match.
                    if (row.Match is null || !row.IsStartable)
                    {
                        continue;
                    }

                    ready.Add(new NextUpRowViewModel(
                        row.ApaMatchNumber,
                        round.Title,
                        $"{row.Player1Name} vs {row.Player2Name}",
                        row.Match.TableId is null ? null : row.TableLabel));
                }
            }
        }

        // Only a numbered board has a global order to sort by; for the others the rounds are already
        // in play order and OrderBy would be a no-op, so leave the board's order alone.
        if (ready.Any(row => row.HasNumber))
        {
            ready = ready.OrderBy(row => row.Number ?? int.MaxValue).ToList();
        }

        NextUpCount = ready.Count;
        NextUp = ready.Take(NextUpLimit).ToList();
        NextUpMoreLine = ready.Count > NextUpLimit
            ? $"and {ready.Count - NextUpLimit} more waiting"
            : string.Empty;

        OnPropertyChanged(nameof(NextUp));
        OnPropertyChanged(nameof(NextUpCount));
        OnPropertyChanged(nameof(HasNextUp));
        OnPropertyChanged(nameof(NextUpMoreLine));
        OnPropertyChanged(nameof(HasNextUpMore));
    }

    /// <summary>The official round schedule for the APA team format: one row per printed round
    /// with its published start and sudden-death time. Empty for every other format, which has no
    /// round-level official start.</summary>
    public IReadOnlyList<RoundScheduleSummary> RoundSchedule { get; private set; } = Array.Empty<RoundScheduleSummary>();

    /// <summary>True while the board has an official round schedule to show, so the Display window
    /// can hide the strip entirely for the formats that have none.</summary>
    public bool HasRoundSchedule => RoundSchedule.Count > 0;

    /// <summary>The live round's projections, delegated to the shared monitor so the bindings and
    /// tests here keep the names they always had.</summary>
    public LiveRoundSummary? LiveRound => Live.LiveRound;

    /// <summary>True while there is a round to call live, which gates the Display's live-round panel.</summary>
    public bool HasLiveRound => Live.HasLiveRound;

    public string LiveRoundTitle => Live.LiveRoundTitle;

    public string LiveRoundScheduleLine => Live.LiveRoundScheduleLine;

    public string LiveRoundCountdown => Live.LiveRoundCountdown;

    public string LiveRoundCountdownCaption => Live.LiveRoundCountdownCaption;

    public bool IsLiveRoundSuddenDeath => Live.IsLiveRoundSuddenDeath;

    public bool IsLiveRoundWaiting => Live.IsLiveRoundWaiting;

    public bool IsLiveRoundApproachingSuddenDeath => Live.IsLiveRoundApproachingSuddenDeath;

    public string LiveRoundWarningText => Live.LiveRoundWarningText;

    /// <summary>True while the running-late projection has something to say, which gates the pace
    /// line on the Display.</summary>
    public bool HasPacing => Live.HasPacing;

    /// <summary>"28 min a match · 7 matches left on 4 tables · estimated finish 8:42 PM · running
    /// 15 min late" - the projection over this event's own played matches.</summary>
    public string PacingLine => Live.PacingLine;

    /// <summary>True when the round under way projects past its sudden-death time.</summary>
    public bool IsPacingLate => Live.IsPacingLate;

    /// <summary>Re-reads the live round against the current clock, flagging this window's board.
    /// Called by every board rebuild and by tests that move the clock forward.</summary>
    public void RefreshLiveRound() => Live.Refresh(State.ActiveTournament, Bracket);

    public IEnumerable<TableAssignmentRow> TableAssignments =>
        State.Tables.Select(table => new TableAssignmentRow(table, FindCurrentMatch(table.Id)));

    /// <summary>
    /// The row the Tournament tab already built for the match on this table, so the Now Playing
    /// card carries the same match number as the bracket box (a fresh row here would have no
    /// number attached - see TournamentStateService.RebuildBracketRounds). Null when the table is
    /// free.
    /// </summary>
    private MatchRowViewModel? FindCurrentMatch(Guid tableId)
    {
        var match = State.ActiveTournament?.Matches
            .FirstOrDefault(m => m.TableId == tableId &&
                (m.Status == MatchStatus.Scheduled || m.Status == MatchStatus.InProgress));
        return match is null
            ? null
            : State.Rounds.SelectMany(r => r.Matches).FirstOrDefault(row => row.Match?.Id == match.Id);
    }
}
