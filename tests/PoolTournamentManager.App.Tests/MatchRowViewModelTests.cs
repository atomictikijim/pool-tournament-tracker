using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.App.Tests;

public class MatchRowViewModelTests
{
    private static TournamentEntrant Entrant(string firstName, int seed, int? fargoRate = null) => new()
    {
        Player = new Player { FirstName = firstName, LastName = "Test", FargoRate = fargoRate },
        SeedNumber = seed
    };

    [Fact]
    public void Placeholder_WithBothSlotsUnresolved_ShowsTbdNotBye()
    {
        var row = new MatchRowViewModel((TournamentEntrant?)null, null);

        Assert.True(row.IsPlaceholder);
        Assert.Equal("TBD", row.Player1Name);
        Assert.Equal("TBD", row.Player2Name);
        Assert.Null(row.Player1Seed);
        Assert.Null(row.Player2Seed);
    }

    [Fact]
    public void Placeholder_WithOneSlotResolved_ShowsThatEntrantAndTbdForTheOther()
    {
        var alice = Entrant("Alice", 1);
        var row = new MatchRowViewModel(alice, null);

        Assert.Equal("Alice Test", row.Player1Name);
        Assert.Equal(1, row.Player1Seed);
        Assert.Equal("TBD", row.Player2Name);
        Assert.Null(row.Player2Seed);
    }

    [Fact]
    public void Placeholder_HasNoMatchState()
    {
        var row = new MatchRowViewModel(Entrant("Alice", 1), Entrant("Bob", 2));

        Assert.False(row.IsStartable);
        Assert.False(row.IsInProgress);
        Assert.False(row.IsComplete);
        Assert.False(row.HasFinishedDuration);
        Assert.Null(row.WinnerName);
        Assert.False(row.IsPlayer1Winner);
        Assert.False(row.IsPlayer2Winner);
        Assert.Equal(string.Empty, row.ElapsedDisplay);

        // Tick() must not throw for a placeholder (no Match to advance a timer on).
        row.Tick();
    }

    [Fact]
    public void RealMatch_StillReportsByeForAnEmptySecondSlot()
    {
        var row = new MatchRowViewModel(new Match { Player1EntrantId = Guid.NewGuid(), Player2EntrantId = null });

        Assert.False(row.IsPlaceholder);
        Assert.Equal("BYE", row.Player2Name);
    }

    [Fact]
    public void RatingDisplay_IsNullWhenNoRatingSystemWasSupplied()
    {
        var row = new MatchRowViewModel(Entrant("Alice", 1, fargoRate: 700), Entrant("Bob", 2, fargoRate: 500));

        Assert.Null(row.Player1RatingDisplay);
        Assert.Null(row.Player2RatingDisplay);
    }

    [Fact]
    public void RatingDisplay_ReflectsTheSuppliedRatingSystem_ForAPlaceholderRow()
    {
        var row = new MatchRowViewModel(Entrant("Alice", 1, fargoRate: 700), Entrant("Bob", 2, fargoRate: 500), RatingSystem.Fargo);

        Assert.Equal("700", row.Player1RatingDisplay);
        Assert.Equal("500", row.Player2RatingDisplay);
    }

    [Fact]
    public void RatingDisplay_IsNullForAByeSlot_EvenWithARatingSystemSupplied()
    {
        var match = new Match { Player1EntrantId = Guid.NewGuid(), Player2EntrantId = null };
        var row = new MatchRowViewModel(match, RatingSystem.Fargo);

        Assert.Null(row.Player2RatingDisplay);
    }

    [Fact]
    public void SelectedTableId_WritesTheMatchAndRaisesThePick()
    {
        var match = new Match { Player1EntrantId = Guid.NewGuid(), Player2EntrantId = Guid.NewGuid() };
        var table = new Table { Label = "Table 2" };
        var row = new MatchRowViewModel(match, null, new[] { table });
        var picks = 0;
        row.TablePicked += (_, _) => picks++;

        row.SelectedTableId = table.Id;

        Assert.Equal(table.Id, match.TableId);
        Assert.Equal(table.Id, row.SelectedTableId);
        Assert.Equal(1, picks);
    }

    [Fact]
    public void SelectedTableId_RaisesOnlyWhenTheValueActuallyChanges()
    {
        var match = new Match { Player1EntrantId = Guid.NewGuid(), Player2EntrantId = Guid.NewGuid() };
        var table = new Table { Label = "Table 3" };
        var row = new MatchRowViewModel(match, null, new[] { table });
        var picks = 0;
        row.TablePicked += (_, _) => picks++;

        row.SelectedTableId = table.Id;
        row.SelectedTableId = table.Id;   // e.g. the picker re-resolving after its list was refreshed

        Assert.Equal(1, picks);

        row.SelectedTableId = null;       // clearing the pick is a change, and is saved too

        Assert.Null(match.TableId);
        Assert.Equal(2, picks);
    }

    [Fact]
    public void SetAvailableTables_DropsAPlaceholderSlotToAnEmptyList()
    {
        var row = new MatchRowViewModel(Entrant("Alice", 1), Entrant("Bob", 2));

        row.SetAvailableTables(new[] { new Table { Label = "Table 1" } });

        // A slot with no match yet has no picker, so it never advertises tables.
        Assert.Empty(row.AvailableTables);
    }

    [Fact]
    public void RunningMatch_ShowsALiveTimerWithNoRecordedPrefix()
    {
        var row = new MatchRowViewModel(new Match
        {
            Player1EntrantId = Guid.NewGuid(),
            Player2EntrantId = Guid.NewGuid(),
            Status = MatchStatus.InProgress,
            StartedAtUtc = DateTime.UtcNow.AddMinutes(-2)
        });

        Assert.False(row.IsBeingCorrected);
        Assert.StartsWith("02:", row.ElapsedLabel);
        Assert.Equal(row.ElapsedDisplay, row.ElapsedLabel);
    }

    [Fact]
    public void ReopenedMatch_ShowsItsRecordedDuration_NotAClockRunningFromTheOldStart()
    {
        // What ReopenMatch leaves behind: back In Progress, with the original start and finish times.
        var startedAt = new DateTime(2026, 12, 2, 19, 0, 0, DateTimeKind.Utc);
        var row = new MatchRowViewModel(new Match
        {
            Player1EntrantId = Guid.NewGuid(),
            Player2EntrantId = Guid.NewGuid(),
            Status = MatchStatus.InProgress,
            StartedAtUtc = startedAt,
            FinishedAtUtc = startedAt.AddMinutes(4).AddSeconds(12)
        });

        Assert.True(row.IsBeingCorrected);
        Assert.Equal("04:12", row.ElapsedDisplay);
        Assert.Equal("Recorded 04:12", row.ElapsedLabel);

        // The shared one-second timer must leave it exactly as it was - a correction never adds
        // table time to a match that has already finished.
        row.Tick();
        Assert.Equal("Recorded 04:12", row.ElapsedLabel);
    }
}
