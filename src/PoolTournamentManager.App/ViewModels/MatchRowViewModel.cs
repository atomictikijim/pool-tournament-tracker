using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

public class MatchRowViewModel : ObservableObject
{
    public Match? Match { get; }

    /// <summary>
    /// The number this slot carries on the modified board, counted across the whole field as one
    /// bracket: 1-13 for a single grouping of 8 (exactly the APA sheet), continuing on for a bigger
    /// field so no two boxes share a number. Null for every other format - see
    /// BracketGenerationService.ApaMatchNumber.
    /// </summary>
    public int? ApaMatchNumber { get; init; }

    public bool HasApaMatchNumber => ApaMatchNumber is not null;

    /// <summary>
    /// The helper line printed under a box whose loser plays on elsewhere: the printed APA match
    /// number the loser drops into ("Loser to 10"). Modified Single Elimination only - the formats
    /// that are scored off the APA's printed board - and null on a box whose loser is eliminated,
    /// so the line collapses and the card keeps its height.
    /// See TournamentStateService.BuildLoserToLabel.
    /// </summary>
    public string? LoserToLabel { get; init; }

    public bool HasLoserToLabel => LoserToLabel is not null;

    /// <summary>The table this match is assigned to ("Table 3"), shown alongside the live clock so
    /// the match can be called by its number and table together. Null before a table is picked.</summary>
    public string? TableLabel { get; private set; }

    /// <summary>
    /// The bracket node this row stands for - the key the bracket layout uses to find the box
    /// another box's winner or loser advances into (see BracketLayoutBuilder). Null outside an
    /// elimination bracket.
    /// </summary>
    public Guid? NodeId { get; init; }

    /// <summary>The node this box's winner advances into: the next round's match on the same side of
    /// the bracket, or the final stage / grand final it feeds.</summary>
    public Guid? WinnerFeedsNodeId { get; init; }

    /// <summary>The node this box's loser drops into - a losers-bracket match, or (in a two-entrant
    /// double elimination) the grand final. Null when losing here eliminates the entrant, so the
    /// layout draws a drop line only where the loser actually plays on.</summary>
    public Guid? LoserFeedsNodeId { get; init; }

    public bool HasTableLabel => TableLabel is not null;

    /// <summary>True while this box has a table picked or assigned, so its Clear button only offers
    /// something to clear. Follows the same write-through the picker uses.</summary>
    public bool HasSelectedTable => Match?.TableId is not null;

    /// <summary>
    /// Keeps the box's table label in step when the assignment changes on a live board - the board
    /// rebuild sets it at construction, and a pick (including moving a match mid-rack) updates it on
    /// the same row rather than rebuilding the board out from under the picker.
    /// </summary>
    public void SetTableLabel(string? label)
    {
        if (TableLabel == label)
        {
            return;
        }

        TableLabel = label;
        OnPropertyChanged(nameof(TableLabel));
        OnPropertyChanged(nameof(HasTableLabel));
    }

    private readonly TournamentEntrant? _placeholderPlayer1;
    private readonly TournamentEntrant? _placeholderPlayer2;
    private readonly RatingSystem? _ratingSystem;

    /// <summary>
    /// True for a bracket slot whose match hasn't materialized yet (both entrant slots aren't
    /// known, or only one is). Never represents a bye - Round 1's byes are always resolved
    /// immediately at creation, and every later-round/Grand-Final node always needs two real
    /// winners to arrive - so an empty placeholder slot always means "TBD", never "BYE".
    /// </summary>
    public bool IsPlaceholder => Match is null;

    public string Player1Name => Match is not null
        ? Match.Player1Entrant?.DisplayName ?? "TBD"
        : _placeholderPlayer1?.DisplayName ?? "TBD";
    public string Player2Name => Match is not null
        ? (Match.Player2EntrantId is null ? "BYE" : Match.Player2Entrant?.DisplayName ?? "TBD")
        : _placeholderPlayer2?.DisplayName ?? "TBD";
    public bool IsStartable => Match is not null && Match.Status == MatchStatus.Scheduled && !Match.IsBye;
    public bool IsInProgress => Match?.Status == MatchStatus.InProgress;
    public bool IsComplete => Match?.Status == MatchStatus.Completed;

    /// <summary>
    /// True when this match was a walkover rather than played - an entrant withdrew or didn't show, so
    /// their opponent was given the win. Its box shows a winner and a forfeit note instead of scores.
    /// </summary>
    public bool IsForfeit => Match?.IsForfeit == true;

    /// <summary>True while the match's tournament is locked, so its result may not be corrected. Set
    /// by the board rebuild from <see cref="Tournament.IsLocked"/>.</summary>
    public bool IsTournamentLocked { get; set; }

    /// <summary>
    /// True for a completed match whose score a director may still correct. Byes are excluded: they
    /// are filled in automatically from the field size and never have a score to fix. A locked
    /// tournament excludes every match: its record is final until it is unlocked.
    /// </summary>
    public bool CanReopen => !IsTournamentLocked && IsComplete && Match?.Player2EntrantId is not null;

    /// <summary>True only for a completed match that was actually timed (not an auto-completed
    /// bye, which never gets a StartedAtUtc) - gates the "Finished in ..." duration display.</summary>
    public bool HasFinishedDuration => IsComplete && Match?.StartedAtUtc is not null;

    /// <summary>
    /// The completed box's footer line: a played match's duration, and a walkover's forfeit note in the
    /// same place. The box has a fixed height, so the walkover text takes the slot rather than adding a
    /// line that would be clipped.
    /// </summary>
    public bool ShowFinishedDuration => HasFinishedDuration && !IsForfeit;

    /// <summary>
    /// True while a completed match has been reopened for correction: it is back In Progress but still
    /// carries the FinishedAtUtc it was recorded with. Its duration is history, not a running clock -
    /// see <see cref="ElapsedLabel"/>.
    /// </summary>
    public bool IsBeingCorrected => IsInProgress && Match?.FinishedAtUtc is not null;
    public string? WinnerName => Match?.WinnerEntrantId is null
        ? null
        : Match.WinnerEntrantId == Match.Player1EntrantId
            ? Player1Name
            : Player2Name;
    public bool IsPlayer1Winner => Match?.WinnerEntrantId is not null && Match.WinnerEntrantId == Match.Player1EntrantId;
    public bool IsPlayer2Winner => Match?.WinnerEntrantId is not null && Match.WinnerEntrantId == Match.Player2EntrantId;

    /// <summary>Tables this box may be given, for the table-picker ComboBox - every table no other
    /// unfinished match already holds, in numerical order. See
    /// TournamentStateService.ComputeAvailableTables, and SetAvailableTables for how the list is
    /// kept current while the board is live.</summary>
    public IReadOnlyList<Table> AvailableTables { get; private set; }

    /// <summary>
    /// The table picked for this box, bound two-way by the picker (SelectedValuePath="Id"). The pick
    /// lands on the match at once, so anything that reads the tournament - including a reload from
    /// the database - sees it, and <see cref="TablePicked"/> tells the service to write it.
    /// </summary>
    public Guid? SelectedTableId
    {
        get => Match?.TableId;
        set
        {
            if (Match is null || Match.TableId == value)
            {
                return;
            }

            Match.TableId = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelectedTable));
            TablePicked?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Raised once a table has been picked (or cleared) on this box. The pick is already on
    /// the match, so a handler only has to persist it and keep the other pickers current.</summary>
    public event EventHandler? TablePicked;

    /// <summary>
    /// Applies a table chosen for this box by a bulk action (see "Assign tables" on the round table
    /// sheet) without raising <see cref="TablePicked"/>: the batch is saved once by its caller,
    /// where a picker's own pick saves itself the moment it is made.
    /// </summary>
    public void ApplyTableAssignment(Guid tableId)
    {
        if (Match is null || Match.TableId == tableId)
        {
            return;
        }

        Match.TableId = tableId;
        OnPropertyChanged(nameof(SelectedTableId));
        OnPropertyChanged(nameof(HasSelectedTable));
    }

    /// <summary>
    /// Replaces this box's picker list in place. Deliberately not a rebuild of the board: the list
    /// changes while the director's picker is still committing the pick that caused it, and tearing
    /// the rows down at that moment would pull the control out from under them. A placeholder slot
    /// has no match and never gets a picker, so it keeps an empty list.
    /// </summary>
    public void SetAvailableTables(IReadOnlyList<Table> tables)
    {
        AvailableTables = Match is null ? Array.Empty<Table>() : tables;
        OnPropertyChanged(nameof(AvailableTables));
    }

    public int? Player1Seed => Match is not null ? Match.Player1Entrant?.SeedNumber : _placeholderPlayer1?.SeedNumber;
    public int? Player2Seed => Match is not null
        ? (Match.Player2EntrantId is null ? null : Match.Player2Entrant?.SeedNumber)
        : _placeholderPlayer2?.SeedNumber;

    /// <summary>The entrant's rating for whichever system the tournament was seeded by (null if
    /// the tournament wasn't seeded by rating, e.g. random-draw or team formats).</summary>
    public string? Player1RatingDisplay => GetRatingDisplay(Match is not null ? Match.Player1Entrant : _placeholderPlayer1);
    public string? Player2RatingDisplay => Match is not null
        ? (Match.Player2EntrantId is null ? null : GetRatingDisplay(Match.Player2Entrant))
        : GetRatingDisplay(_placeholderPlayer2);

    private string? GetRatingDisplay(TournamentEntrant? entrant) =>
        _ratingSystem is null ? null : SeedingService.GetRatingDisplay(entrant?.Player, _ratingSystem.Value);

    /// <summary>Per-line projections used by the read-only bracket-tree display.</summary>
    public PlayerLineViewModel Player1Line => new(Player1Name, Match?.Player1Score, IsPlayer1Winner, Player1Seed, Player1RatingDisplay);
    public PlayerLineViewModel Player2Line => new(Player2Name, Match?.Player2Score, IsPlayer2Winner, Player2Seed, Player2RatingDisplay);

    /// <summary>
    /// Elapsed time as "mm:ss" (or "h:mm:ss" past an hour) - live while in progress (measured
    /// against now), frozen at the final duration once completed, empty before the match starts
    /// (including a placeholder row, which has no match to start).
    /// </summary>
    public string ElapsedDisplay => FormatElapsed(RecordedElapsed);

    /// <summary>
    /// The in-progress box's time line. A reopened match is In Progress but its clock must not run on
    /// from the start time it was first played at, so it shows the duration it was recorded with
    /// ("Recorded 04:12") instead of a bare mm:ss that reads like the match is being timed again.
    /// </summary>
    public string ElapsedLabel => IsBeingCorrected
        ? $"Recorded {FormatElapsed(RecordedElapsed)}"
        : ElapsedDisplay;

    /// <summary>The match's duration - measured against now while it is still being played, and the
    /// recorded StartedAtUtc-to-FinishedAtUtc span once it has a finish time (including a reopened
    /// match, so correcting a score can't inflate its time on the table).</summary>
    private TimeSpan? RecordedElapsed => Match?.StartedAtUtc is { } startedAt
        ? (Match.FinishedAtUtc ?? DateTime.UtcNow) - startedAt
        : null;

    private static string FormatElapsed(TimeSpan? elapsed) => elapsed is { } value
        ? value.TotalHours >= 1
            ? value.ToString(@"h\:mm\:ss")
            : value.ToString(@"mm\:ss")
        : string.Empty;

    public MatchRowViewModel(Match match, RatingSystem? ratingSystem = null, IReadOnlyList<Table>? availableTables = null)
    {
        Match = match;
        _ratingSystem = ratingSystem;
        AvailableTables = availableTables ?? Array.Empty<Table>();
    }

    /// <summary>A bracket slot whose match hasn't materialized yet - shows whichever entrant(s)
    /// have already arrived via a prior round's result, "TBD" for the rest.</summary>
    public MatchRowViewModel(TournamentEntrant? player1, TournamentEntrant? player2, RatingSystem? ratingSystem = null)
    {
        Match = null;
        _placeholderPlayer1 = player1;
        _placeholderPlayer2 = player2;
        _ratingSystem = ratingSystem;
        AvailableTables = Array.Empty<Table>();
    }

    /// <summary>Called once a second by TournamentStateService's shared timer to refresh the
    /// live elapsed display for whichever matches are currently in progress. A reopened match has
    /// nothing to advance - it is showing its recorded duration - so it is left alone.</summary>
    public void Tick()
    {
        if (IsInProgress && !IsBeingCorrected)
        {
            OnPropertyChanged(nameof(ElapsedDisplay));
            OnPropertyChanged(nameof(ElapsedLabel));
        }
    }
}
