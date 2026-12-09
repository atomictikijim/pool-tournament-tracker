using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The note a start shows when the last run did not shut down: it names the run's start, every match
/// (or ring game, or chip event) the record says was in play, and the short list of things to check.
/// The words come from the saved rows only, so the note can never claim more than the data holds.
/// </summary>
public class RestartNoteBuilderTests
{
    private static readonly DateTime StartedUtc = new(2026, 12, 9, 21, 14, 0, DateTimeKind.Utc);

    /// <summary>A fixed local clock, so the note reads the same on every machine.</summary>
    private static DateTime ToLocal(DateTime utc) => utc.AddHours(1);

    private static TournamentEntrant Entrant(Tournament tournament, string first, string last)
    {
        var entrant = new TournamentEntrant
        {
            TournamentId = tournament.Id,
            Player = new Player { FirstName = first, LastName = last }
        };
        tournament.Entrants.Add(entrant);
        return entrant;
    }

    private static Tournament NewRunningTournament()
    {
        var tournament = new Tournament
        {
            Name = "Thursday Cup",
            Format = TournamentFormat.SingleElimination,
            Status = TournamentStatus.InProgress
        };
        var table = new Table { Label = "Table 2" };
        tournament.Tables.Add(table);

        var ann = Entrant(tournament, "Ann", "Lee");
        var ben = Entrant(tournament, "Ben", "Ortiz");
        tournament.Matches.Add(new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = ann.Id,
            Player2EntrantId = ben.Id,
            Player1Score = 3,
            Player2Score = 1,
            Status = MatchStatus.InProgress,
            TableId = table.Id,
            StartedAtUtc = StartedUtc.AddMinutes(20)
        });
        return tournament;
    }

    [Fact]
    public void TheNote_NamesTheMatchInPlay_AndSaysWhatToCheck()
    {
        var note = RestartNoteBuilder.Build(new[] { NewRunningTournament() }, StartedUtc, ToLocal);

        // The run's start is the director's local time, in the same shape the rest of the app uses.
        Assert.Contains("9 December 2026 at 22:14", note.Headline);
        Assert.Contains("did not shut down", note.Headline);

        var line = Assert.Single(note.InPlay);
        Assert.Equal("Thursday Cup: Ann Lee 3 - 1 Ben Ortiz on Table 2.", line);
        Assert.False(note.NothingWasInPlay);

        // One check names the scores, and one names the place the leftovers are listed.
        Assert.Contains(note.Check, c => c.Contains("Look at each score"));
        Assert.Contains(note.Check, c => c.Contains("Check data"));
    }

    [Fact]
    public void AMatchWithoutScores_IsShownAsNoScoreYet()
    {
        var tournament = NewRunningTournament();
        tournament.Matches[0].Player1Score = null;
        tournament.Matches[0].Player2Score = null;

        var note = RestartNoteBuilder.Build(new[] { tournament }, StartedUtc, ToLocal);

        Assert.Equal("Thursday Cup: Ann Lee no score yet Ben Ortiz on Table 2.", Assert.Single(note.InPlay));
    }

    [Fact]
    public void ANoteOnAnIdleRun_SaysNothingWasInPlay()
    {
        var tournament = new Tournament
        {
            Name = "Done",
            Format = TournamentFormat.RoundRobin,
            Status = TournamentStatus.Completed
        };
        Entrant(tournament, "Ann", "Lee");
        tournament.Matches.Add(new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = tournament.Entrants[0].Id,
            Status = MatchStatus.Completed,
            Player1Score = 5,
            Player2Score = 2
        });

        var note = RestartNoteBuilder.Build(new[] { tournament }, StartedUtc, ToLocal);

        Assert.True(note.NothingWasInPlay);
        var check = Assert.Single(note.Check);
        Assert.Contains("Nothing was in play", check);
        Assert.Contains("Backups", check);
    }

    [Fact]
    public void AnEventInProgressWithoutAMatch_SaysSo()
    {
        var tournament = new Tournament
        {
            Name = "League",
            Format = TournamentFormat.RoundRobin,
            Status = TournamentStatus.InProgress
        };
        Entrant(tournament, "Ann", "Lee");

        var note = RestartNoteBuilder.Build(new[] { tournament }, StartedUtc, ToLocal);

        Assert.Equal("League is still in progress, with no match running.", Assert.Single(note.InPlay));
        // No match, so there is no score to compare against the paper sheet.
        Assert.DoesNotContain(note.Check, c => c.Contains("Look at each score"));
    }

    [Fact]
    public void ARingGame_NamesTheRackAndTheShooter()
    {
        var tournament = new Tournament
        {
            Name = "Friday Ring",
            Format = TournamentFormat.RingGame,
            Status = TournamentStatus.InProgress
        };
        var ann = Entrant(tournament, "Ann", "Lee");
        tournament.RingGame = new RingGameDetail
        {
            TournamentId = tournament.Id,
            CurrentRackNumber = 4,
            CurrentShooterEntrantId = ann.Id
        };

        var note = RestartNoteBuilder.Build(new[] { tournament }, StartedUtc, ToLocal);

        Assert.Equal("Friday Ring: rack 4, up: Ann Lee.", Assert.Single(note.InPlay));
    }

    [Fact]
    public void MoneyOnRecord_AddsTheTickToTheCheckList()
    {
        var tournament = NewRunningTournament();
        tournament.Entrants[0].PrizePaid = 24m;
        tournament.Entrants[0].PrizePaidAtUtc = StartedUtc;

        var note = RestartNoteBuilder.Build(new[] { tournament }, StartedUtc, ToLocal);

        Assert.Contains(note.Check, c => c.Contains("money ticks"));
    }

    [Fact]
    public void AnArchivedEvent_IsNotInPlay()
    {
        var tournament = NewRunningTournament();
        tournament.IsArchived = true;

        var note = RestartNoteBuilder.Build(new[] { tournament }, StartedUtc, ToLocal);

        Assert.True(note.NothingWasInPlay);
    }
}
