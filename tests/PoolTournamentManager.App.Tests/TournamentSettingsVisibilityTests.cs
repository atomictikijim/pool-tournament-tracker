using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Locks down which formats show the "Seed by rating" control and the entry-fee/prize-payout
/// section on the Tournament Settings form: only the formats that seed offer seeding, and only the
/// formats that can pay a prize pool show the money fields (Modified Single Elimination is a
/// no-prize qualifier, Ring Game has its own buy-in model - see PrizePayoutService). Every format is
/// listed, so a new one has to choose its visibility deliberately instead of inheriting a default.
/// </summary>
public class TournamentSettingsVisibilityTests
{
    // These properties are pure format predicates, so the context is never queried and needs no schema.
    private static PoolTournamentDbContext NewContext() => new(
        new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options);

    private static TournamentViewModel NewViewModel(PoolTournamentDbContext ctx)
    {
        var tournamentRepo = new TournamentRepository(ctx);
        return new TournamentViewModel(tournamentRepo, new PlayerRepository(ctx), new TeamRepository(ctx),
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), new TournamentStateService(tournamentRepo));
    }

    public static TheoryData<TournamentFormat, bool> SeedByRatingByFormat => new()
    {
        { TournamentFormat.SingleElimination, true },
        { TournamentFormat.DoubleElimination, true },
        { TournamentFormat.RoundRobin, true },
        { TournamentFormat.ModifiedSingleElimination, false }, // always draws round 1 at random
        { TournamentFormat.RingGame, false },                 // nothing to seed
        { TournamentFormat.ChipTournament, false },           // chips by rating instead, not seeding
    };

    [Theory]
    [MemberData(nameof(SeedByRatingByFormat))]
    public void SeedByRating_ShowsOnlyForFormatsThatSeed(TournamentFormat format, bool expected)
    {
        using var ctx = NewContext();
        var vm = NewViewModel(ctx);

        vm.NewTournamentFormat = format;

        Assert.Equal(expected, vm.ShowSeedByRating);
    }

    [Fact]
    public void SeedByRating_HiddenWhenTeamsAreTheEntrants()
    {
        using var ctx = NewContext();
        var vm = NewViewModel(ctx);
        vm.NewTournamentFormat = TournamentFormat.SingleElimination;

        vm.UseTeams = true;

        Assert.False(vm.ShowSeedByRating);
    }

    public static TheoryData<TournamentFormat, bool> EntryFeeByFormat => new()
    {
        { TournamentFormat.SingleElimination, true },
        { TournamentFormat.DoubleElimination, true },
        { TournamentFormat.RoundRobin, true },
        { TournamentFormat.ChipTournament, true },
        { TournamentFormat.ModifiedSingleElimination, false }, // no prize pool for a qualifier
        { TournamentFormat.RingGame, false },                  // buy-in and money-ball payouts instead
    };

    [Theory]
    [MemberData(nameof(EntryFeeByFormat))]
    public void EntryFeeSection_ShowsOnlyForFormatsThatCanPayAPrizePool(TournamentFormat format, bool expected)
    {
        using var ctx = NewContext();
        var vm = NewViewModel(ctx);

        vm.NewTournamentFormat = format;

        Assert.Equal(expected, vm.ShowEntryFeeSection);
    }

    [Fact]
    public void SwitchingFormat_RaisesChangeNotificationForBothVisibilityProperties()
    {
        using var ctx = NewContext();
        var vm = NewViewModel(ctx);
        var changed = new List<string?>();
        ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.NewTournamentFormat = TournamentFormat.RingGame;

        // Without these the form keeps the previous format's fields on screen.
        Assert.Contains(nameof(TournamentViewModel.ShowSeedByRating), changed);
        Assert.Contains(nameof(TournamentViewModel.ShowEntryFeeSection), changed);
    }
}
