using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The money window and the save behind it: a tournament's entry fee, host cut and paid places can be
/// changed while it is running or after it has finished, and only those values are written - the
/// field, the bracket and the results stay exactly as they were. A finished event's places and any
/// entry fees already taken are called out before the save.
/// </summary>
public class TournamentMoneyTests : IDisposable
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"ptm-money-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public TournamentMoneyTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private static TournamentViewModel NewViewModel(PoolTournamentDbContext ctx)
    {
        var tournamentRepo = new TournamentRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        return new TournamentViewModel(
            tournamentRepo,
            new PlayerRepository(ctx),
            new TeamRepository(ctx),
            new BracketGenerationService(),
            new RoundRobinSchedulingService(),
            new RingGameService(),
            new ChipGameService(),
            state);
    }

    /// <summary>A four-player Single Elimination tournament, drawn from scratch.</summary>
    private static Tournament NewBracketTournament(PoolTournamentDbContext ctx, int players = 4)
    {
        var tournament = new Tournament
        {
            Name = "Cup",
            Format = TournamentFormat.SingleElimination,
            EntryFee = 10m,
            HostFeePercentage = 20m
        };
        for (var i = 1; i <= players; i++)
        {
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                SeedNumber = i,
                Player = new Player { FirstName = "Player", LastName = i.ToString() }
            });
        }

        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 1, Percentage = 60m });
        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 2, Percentage = 40m });
        new BracketGenerationService().GenerateSingleElimination(tournament);
        ctx.Tournaments.Add(tournament);
        return tournament;
    }

    [Fact]
    public void Preview_ShowsTheFeesTheHostCutAndThePool()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        var editor = new TournamentMoneyViewModel(tournament);

        Assert.Equal(40m, editor.TotalEntryFees);   // 4 players at $10
        Assert.Equal(8m, editor.HostCut);           // 20% of $40
        Assert.Equal(32m, editor.PrizePool);        // whole dollars
        Assert.Contains("Prize pool", editor.Summary);
        Assert.Equal(100m, editor.PercentageTotal);
        Assert.True(editor.CanSave);
        Assert.False(editor.HasError);
    }

    [Fact]
    public async Task Money_CanBeChanged_AfterTheMatchesHaveStarted()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        tournament.Status = TournamentStatus.InProgress;
        await ctx.SaveChangesAsync();
        var matchesBefore = tournament.Matches.Count;
        var entrantsBefore = tournament.Entrants.Count;
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        editor!.EntryFee = 25m;
        editor.HostFeePercentage = 10m;
        editor.PayoutPlaceCount = 3;
        editor.Places[0].Percentage = 50m;
        editor.Places[1].Percentage = 30m;
        editor.Places[2].Percentage = 20m;

        var message = await viewModel.SaveMoneySettingsAsync(editor);
        Assert.NotNull(message);
        Assert.Contains("3 paid places", message);

        // Read it back from a fresh context: the money is on the row, the content was not rebuilt.
        using var verify = NewContext();
        var stored = verify.Tournaments
            .Include(t => t.PrizePlaces)
            .Include(t => t.Entrants)
            .Include(t => t.Matches)
            .Include(t => t.Bracket)
            .Single(t => t.Id == tournament.Id);

        Assert.Equal(25m, stored.EntryFee);
        Assert.Equal(10m, stored.HostFeePercentage);
        Assert.Equal(new[] { 50m, 30m, 20m }, stored.PrizePlaces.OrderBy(p => p.Place).Select(p => p.Percentage));
        Assert.Equal(entrantsBefore, stored.Entrants.Count);
        Assert.True(matchesBefore > 0);
        Assert.Equal(matchesBefore, stored.Matches.Count);   // the bracket was not rebuilt
        Assert.NotNull(stored.Bracket);
        Assert.Equal(TournamentStatus.InProgress, stored.Status);
    }

    [Fact]
    public async Task SavingTheMoney_ReplacesTheOldPaidPlaces()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        editor!.PayoutPlaceCount = 1;
        editor.Places[0].Percentage = 100m;
        await viewModel.SaveMoneySettingsAsync(editor);

        using var verify = NewContext();
        var places = verify.TournamentPrizePlaces.Where(p => p.TournamentId == tournament.Id).ToList();
        Assert.Single(places);
        Assert.Equal(1, places[0].Place);
        Assert.Equal(100m, places[0].Percentage);
    }

    [Fact]
    public void AFinishedTournament_WarnsThatItsPlacesMayAlreadyBePaid()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        tournament.Status = TournamentStatus.Completed;
        var editor = new TournamentMoneyViewModel(tournament);

        Assert.True(editor.HasWarning);
        Assert.Contains("may already have been paid out", editor.WarningText);
        Assert.Contains("1st place", editor.WarningText);
        Assert.Contains("2nd place", editor.WarningText);
        Assert.Contains("not adjusted", editor.WarningText);
    }

    [Fact]
    public void CollectedEntryFees_AreCalledOutBeforeTheSave()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        tournament.Entrants[0].EntryFeePaid = 10m;
        var editor = new TournamentMoneyViewModel(tournament);

        Assert.True(editor.HasWarning);
        Assert.Contains("already recorded as paid", editor.WarningText);
        Assert.Contains("still to collect", editor.WarningText);
    }

    [Fact]
    public void ARunningTournamentWithNothingTaken_HasNoWarning()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        tournament.Status = TournamentStatus.InProgress;
        var editor = new TournamentMoneyViewModel(tournament);

        Assert.False(editor.HasWarning);
        Assert.Equal(string.Empty, editor.WarningText);
    }

    [Fact]
    public void PlacesMustAddUpTo100Percent_BeforeTheMoneyCanBeSaved()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        var editor = new TournamentMoneyViewModel(tournament);

        editor.Places[0].Percentage = 70m;   // 70 + 40

        Assert.False(editor.CanSave);
        Assert.True(editor.HasError);
        Assert.Contains("100%", editor.Error);

        editor.Places[0].Percentage = 60m;
        Assert.True(editor.CanSave);

        editor.HostFeePercentage = 120m;
        Assert.False(editor.CanSave);
        Assert.Contains("between 0 and 100", editor.Error);

        editor.HostFeePercentage = 20m;
        editor.EntryFee = -1m;
        Assert.False(editor.CanSave);
        Assert.Contains("can't be negative", editor.Error);
    }

    [Fact]
    public async Task MoneyIsNotOfferedForRingGameOrALockedTournament()
    {
        using var ctx = NewContext();
        var ringGame = new Tournament { Name = "Ring", Format = TournamentFormat.RingGame };
        var locked = new Tournament
        {
            Name = "Done",
            Format = TournamentFormat.RoundRobin,
            Status = TournamentStatus.Completed,
            IsLocked = true
        };
        ctx.Tournaments.AddRange(ringGame, locked);
        await ctx.SaveChangesAsync();

        var viewModel = NewViewModel(ctx);
        await viewModel.State.LoadTournamentsAsync();

        viewModel.SelectedTournamentSummary = viewModel.State.Tournaments.Single(t => t.Id == ringGame.Id);
        Assert.False(viewModel.CanEditTournamentMoney);

        viewModel.SelectedTournamentSummary = viewModel.State.Tournaments.Single(t => t.Id == locked.Id);
        Assert.False(viewModel.CanEditTournamentMoney);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(file))
            {
                try { File.Delete(file); } catch { }
            }
        }
    }
}
