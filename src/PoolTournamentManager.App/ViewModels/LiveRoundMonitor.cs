using System.Globalization;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// The round the board is up to and its sudden-death countdown, shared by the Tournament tab and the
/// Display window: one RoundScheduleService.FindLiveRound call over the matches, one clock, and one
/// set of projected properties, so the two screens can never disagree about where the round stands.
/// Each window hands in its own BracketLayout on every refresh, because that is the board whose
/// boxes carry the sudden-death flags.
/// </summary>
public sealed class LiveRoundMonitor : ObservableObject
{
    /// <summary>The wall clock the countdown reads. A delegate rather than DateTime.Now at each call
    /// site so a test can move the clock without waiting for it.</summary>
    private readonly Func<DateTime> _now;

    /// <summary>Once a second while a window is open: recounts the countdown, and flags the round's
    /// unfinished matches the moment the deadline passes.</summary>
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>The board the sudden-death flags are written to - replaced on every rebuild by
    /// whichever window owns it.</summary>
    private BracketLayout _board = new();

    /// <summary>The tournament the live round and the pace come from, kept so the once-a-second tick
    /// can re-project without a rebuild.</summary>
    private Tournament? _tournament;

    private static readonly TimeSpan OneMinute = TimeSpan.FromMinutes(1);

    public LiveRoundMonitor(Func<DateTime> now)
    {
        _now = now;
        _clock.Tick += (_, _) => Tick();
    }

    /// <summary>Starts the countdown ticking. Called when a window opens, so a monitor built (and
    /// thrown away) without one - a test, or the DI container's temporary instance - never leaves a
    /// timer running.</summary>
    public void Start() => _clock.Start();

    /// <summary>Stops the countdown when the window closes.</summary>
    public void Stop() => _clock.Stop();

    /// <summary>
    /// The round the board is up to: the first printed stage with a match still to play (see
    /// RoundScheduleService.FindLiveRound). Null when no tournament is open, for a format with no
    /// round schedule, and once every stage has played out.
    /// </summary>
    public LiveRoundSummary? LiveRound { get; private set; }

    /// <summary>The printed stage the live round is, so a caller can look up (or publish) that stage's
    /// own schedule entry - the Tournament tab edits the live round's start in place.</summary>
    public RoundStage? LiveStage { get; private set; }

    /// <summary>True while there is a round to call live, which gates the live-round panel.</summary>
    public bool HasLiveRound => LiveRound is not null;

    public string LiveRoundTitle => LiveRound?.Title ?? string.Empty;

    /// <summary>"Start 3/14 9:00 AM  ·  Sudden death 3/14 12:45 PM" - both published times, so the
    /// board and the printed sheet agree on the deadline the countdown is running to.</summary>
    public string LiveRoundScheduleLine => LiveRound is { } live
        ? $"Start {live.StartDisplay}  ·  Sudden death {live.SuddenDeathDisplay}"
        : string.Empty;

    /// <summary>The countdown itself, e.g. "1:23:45", "SUDDEN DEATH", or "—" without a deadline.</summary>
    public string LiveRoundCountdown => LiveRound?.CountdownDisplay(_now()) ?? string.Empty;

    public string LiveRoundCountdownCaption => LiveRound?.CountdownCaption(_now()) ?? string.Empty;

    /// <summary>True from the round's sudden-death time on: the countdown turns red, and the board
    /// flags the round's unfinished matches.</summary>
    public bool IsLiveRoundSuddenDeath => LiveRound?.IsSuddenDeath(_now()) ?? false;

    /// <summary>True while the published official start is still ahead: the panel then says it is
    /// waiting for the start rather than counting down a time limit that has not begun.</summary>
    public bool IsLiveRoundWaiting => LiveRound?.IsWaitingForStart(_now()) ?? false;

    /// <summary>True during the last ten minutes before sudden death, which shows the warning
    /// banner under the live-round panel.</summary>
    public bool IsLiveRoundApproachingSuddenDeath =>
        LiveRound?.IsApproachingSuddenDeath(_now()) ?? false;

    /// <summary>"sudden death in 9:42" while the warning banner is showing, empty otherwise.</summary>
    public string LiveRoundWarningText => LiveRound?.WarningText(_now()) ?? string.Empty;

    /// <summary>
    /// The running-late projection (see <see cref="TournamentPaceService"/>): this event's own
    /// average match length, the matches left across the tables, and the finish they project to.
    /// Null until a match has actually been played to a finish and something is left to play.
    /// </summary>
    public PacingProjection? Pace { get; private set; }

    /// <summary>True while there is a projection to show, which gates the Display's pace line.</summary>
    public bool HasPacing => Pace is not null;

    /// <summary>
    /// "28 min a match  ·  7 matches left on 4 tables  ·  estimated finish 8:42 PM", plus - when the
    /// round under way has a published start and time limit - how far past that round's sudden-death
    /// time the projection lands. Empty while there is nothing to project from.
    /// </summary>
    public string PacingLine
    {
        get
        {
            if (Pace is not { } pace)
            {
                return string.Empty;
            }

            var minutes = Math.Max(1, (int)Math.Round(pace.AverageMatchDuration.TotalMinutes));
            var matches = pace.RemainingMatchCount == 1 ? "match" : "matches";
            var tables = pace.TableCount == 1 ? "table" : "tables";
            var line = $"{minutes} min a match  ·  {pace.RemainingMatchCount} {matches} left on "
                + $"{pace.TableCount} {tables}  ·  estimated finish "
                + pace.EstimatedFinish.ToString("h:mm tt", CultureInfo.CurrentCulture);

            if (pace.BehindSchedule is not { } behind)
            {
                return line;
            }

            var delta = (int)Math.Round(Math.Abs(behind.TotalMinutes));
            return behind >= OneMinute
                ? $"{line}  ·  running {delta} min late"
                : behind <= -OneMinute
                    ? $"{line}  ·  {delta} min inside the limit"
                    : $"{line}  ·  right on the limit";
        }
    }

    /// <summary>True when the round under way projects to finish past its sudden-death time - what
    /// turns the pace line red.</summary>
    public bool IsPacingLate => Pace?.BehindSchedule is { } behind && behind >= OneMinute;

    /// <summary>
    /// Re-reads the live round against the current clock and flags (or unflags) the supplied board's
    /// unfinished matches. Called by every board rebuild - the round is a property of the rebuilt
    /// board, which is only settled once the band view, unfinished-only and trace have been applied -
    /// and by tests that move the clock forward.
    /// </summary>
    public void Refresh(Tournament? tournament, BracketLayout board)
    {
        _board = board;
        _tournament = tournament;
        var live = FindLive(tournament);
        LiveStage = live?.Stage;
        LiveRound = live is null ? null : Summarize(tournament!, live);
        ApplySuddenDeathFlags(_now());
        NotifyLiveRound();
        RefreshPace();
    }

    /// <summary>
    /// Re-reads the projection against the current clock. The estimated finish moves with the clock
    /// on purpose: time passing with no match finishing pushes the projection later, which is exactly
    /// what a room that has stalled should see. A round-robin board has no live round to count down,
    /// so this runs before the live-round check rather than inside it.
    /// </summary>
    private void RefreshPace()
    {
        Pace = TournamentPaceService.Project(_tournament, _now());
        OnPropertyChanged(nameof(Pace));
        OnPropertyChanged(nameof(HasPacing));
        OnPropertyChanged(nameof(PacingLine));
        OnPropertyChanged(nameof(IsPacingLate));
    }

    private void Tick()
    {
        RefreshPace();

        if (LiveRound is null)
        {
            return;
        }

        ApplySuddenDeathFlags(_now());
        OnPropertyChanged(nameof(LiveRoundCountdown));
        OnPropertyChanged(nameof(LiveRoundCountdownCaption));
        OnPropertyChanged(nameof(IsLiveRoundSuddenDeath));
        OnPropertyChanged(nameof(IsLiveRoundWaiting));
        OnPropertyChanged(nameof(IsLiveRoundApproachingSuddenDeath));
        OnPropertyChanged(nameof(LiveRoundWarningText));
    }

    private static LiveRound? FindLive(Tournament? tournament) =>
        tournament is null
            ? null
            : RoundScheduleService.FindLiveRound(
                tournament.Bracket, RoundScheduleService.StagesFor(tournament.Format));

    /// <summary>The live stage joined with its own published start and sudden-death time.</summary>
    private static LiveRoundSummary Summarize(Tournament tournament, LiveRound live)
    {
        var startsAt = RoundScheduleService.FindFor(
            tournament.RoundSchedule, live.Stage.Side, live.Stage.RoundNumber)?.StartsAtLocal;

        return new LiveRoundSummary(
            live.Stage.Title,
            startsAt,
            RoundScheduleService.SuddenDeathAt(startsAt, tournament.SuddenDeathMinutes),
            live.UnfinishedNodeIds);
    }

    /// <summary>Flags the live round's unfinished boxes once its sudden-death time has passed, and
    /// clears the flags before then or when there is no round to flag.</summary>
    private void ApplySuddenDeathFlags(DateTime now) =>
        _board.MarkSuddenDeath(
            LiveRound is { } live && live.IsSuddenDeath(now) ? live.UnfinishedNodeIds : Array.Empty<Guid>());

    private void NotifyLiveRound()
    {
        OnPropertyChanged(nameof(LiveRound));
        OnPropertyChanged(nameof(HasLiveRound));
        OnPropertyChanged(nameof(LiveRoundTitle));
        OnPropertyChanged(nameof(LiveRoundScheduleLine));
        OnPropertyChanged(nameof(LiveRoundCountdown));
        OnPropertyChanged(nameof(LiveRoundCountdownCaption));
        OnPropertyChanged(nameof(IsLiveRoundSuddenDeath));
        OnPropertyChanged(nameof(IsLiveRoundWaiting));
        OnPropertyChanged(nameof(IsLiveRoundApproachingSuddenDeath));
        OnPropertyChanged(nameof(LiveRoundWarningText));
        OnPropertyChanged(nameof(PacingLine));
        OnPropertyChanged(nameof(IsPacingLate));
    }
}
