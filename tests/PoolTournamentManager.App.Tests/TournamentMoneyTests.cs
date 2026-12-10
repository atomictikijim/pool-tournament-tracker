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

    /// <summary>A four-player Round Robin with three funded places ($24 / $12 / $4 of a $40 pool).</summary>
    private static Tournament NewRoundRobinTournament(PoolTournamentDbContext ctx)
    {
        var tournament = new Tournament
        {
            Name = "League",
            Format = TournamentFormat.RoundRobin,
            EntryFee = 10m,
            HostFeePercentage = 0m
        };
        for (var i = 1; i <= 4; i++)
        {
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                SeedNumber = i,
                Player = new Player { FirstName = "Player", LastName = i.ToString() }
            });
        }

        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 1, Percentage = 60m });
        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 2, Percentage = 30m });
        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 3, Percentage = 10m });
        new RoundRobinSchedulingService().GenerateSchedule(tournament);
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
    public async Task RecordingAPrizePayment_SavesIt_AndTheWarningNamesThePlace()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        tournament.Status = TournamentStatus.InProgress;
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);

        // One row per place that pays money: 1st $24, 2nd $12, 3rd $4; 4th pays nothing.
        Assert.Equal(3, editor!.Payments.Count);
        Assert.Equal("1st", editor.Payments[0].PlaceDisplay);
        Assert.True(editor.HasPayments);
        Assert.Equal(string.Empty, editor.WarningText);

        var first = editor.Payments[0];
        first.IsPaid = true;
        await editor.PaymentSave;

        Assert.True(first.IsPaid);
        Assert.Contains("recorded as paid", editor.PaymentStatus);
        Assert.Contains("Recorded as paid", editor.WarningText);
        Assert.Contains("1st place", editor.WarningText);
        Assert.Contains(first.EntrantName, editor.WarningText);
        Assert.Contains("not adjusted", editor.WarningText);

        // It is written at once, on the entrant, and survives a fresh read of the database.
        using var verify = NewContext();
        var stored = verify.TournamentEntrants.Single(e => e.Id == first.Entrant.Id);
        Assert.Equal(first.Amount, stored.PrizePaid);
        Assert.NotNull(stored.PrizePaidAtUtc);
    }

    [Fact]
    public async Task UntickingAPrizePayment_KeepsTheRecordAndMarksItTakenBack()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        var second = editor!.Payments[1];

        second.IsPaid = true;
        await editor.PaymentSave;
        Assert.True(second.IsPaid);
        var paidAmount = second.Entrant.PrizePaid;
        var paidAt = second.Entrant.PrizePaidAtUtc;

        second.IsPaid = false;
        await editor.PaymentSave;

        // The tick is off, but the hand-out stays on the record: the amount, the day it was paid and
        // the day the tick was taken back. A mis-click cannot erase money that really moved.
        Assert.False(second.IsPaid);
        Assert.True(second.HasRecord);
        Assert.Equal(paidAmount, second.Entrant.PrizePaid);
        Assert.Equal(paidAt, second.Entrant.PrizePaidAtUtc);
        Assert.NotNull(second.Entrant.PrizePaidClearedAtUtc);
        Assert.Contains("tick cleared", second.PaidDisplay);
        // The note under the row carries the time as well as the day, in this machine's short time shape.
        Assert.Contains(
            second.Entrant.PrizePaidClearedAtUtc!.Value.ToLocalTime().ToString("t"),
            second.PaidDisplay);
        Assert.Contains("marked as not paid", editor.PaymentStatus);
        Assert.Contains("is kept", editor.PaymentStatus);
        Assert.DoesNotContain("Recorded as paid", editor.WarningText);
        Assert.Contains("Taken back", editor.WarningText);
        Assert.Contains("2nd place", editor.WarningText);

        using var verify = NewContext();
        var stored = verify.TournamentEntrants.Single(e => e.Id == second.Entrant.Id);
        Assert.Equal(paidAmount, stored.PrizePaid);
        Assert.NotNull(stored.PrizePaidAtUtc);
        Assert.NotNull(stored.PrizePaidClearedAtUtc);
        Assert.False(stored.IsPrizePaid);
    }

    [Fact]
    public async Task ThePaidTick_NamesThePlaceThePersonAndTheAmount_ForAScreenReader()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        var first = editor!.Payments[0];

        // A listener hears which hand-out this box records, not just "check box".
        Assert.StartsWith("Prize paid to ", first.PaidTickName);
        Assert.Contains(first.EntrantName, first.PaidTickName);
        Assert.Contains(first.PlaceLabel, first.PaidTickName);
        Assert.Contains(first.AmountDisplay, first.PaidTickName);
    }

    [Fact]
    public async Task APaidRow_ShowsTheTimeOfThePayment_SoTwoInOneEveningReadApart()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        var first = editor!.Payments[0];
        var second = editor.Payments[1];

        // Two prizes handed over on the same evening, an hour apart.
        var paidAt = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc);
        first.Entrant.PrizePaid = first.Amount;
        first.Entrant.PrizePaidAtUtc = paidAt;
        second.Entrant.PrizePaid = second.Amount;
        second.Entrant.PrizePaidAtUtc = paidAt.AddHours(1);

        var localFirst = paidAt.ToLocalTime();
        Assert.Contains(localFirst.ToString("d"), first.PaidOnDisplay);   // the day is still there
        Assert.Contains(localFirst.ToString("t"), first.PaidOnDisplay);   // and the time with it
        Assert.Contains(
            paidAt.AddHours(1).ToLocalTime().ToString("t"), second.PaidOnDisplay);
        Assert.NotEqual(first.PaidOnDisplay, second.PaidOnDisplay);
    }

    [Fact]
    public async Task TickingAgainAfterATakenBackRecord_RecordsAFreshPayment()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        var first = editor!.Payments[0];

        first.IsPaid = true;
        await editor.PaymentSave;
        first.IsPaid = false;
        await editor.PaymentSave;
        Assert.NotNull(first.Entrant.PrizePaidClearedAtUtc);

        first.IsPaid = true;
        await editor.PaymentSave;

        // A fresh tick is a fresh hand-out: the record stands again and the taken-back mark is gone.
        Assert.True(first.IsPaid);
        Assert.Null(first.Entrant.PrizePaidClearedAtUtc);
        Assert.Equal(first.Amount, first.Entrant.PrizePaid);
        Assert.DoesNotContain("tick cleared", first.PaidDisplay);
        Assert.Contains("Recorded as paid", editor.WarningText);
        Assert.DoesNotContain("Taken back", editor.WarningText);
    }

    [Fact]
    public async Task ATakenBackRecord_IsNotShownAsPaidOnTheBoard()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        var first = editor!.Payments[0];

        first.IsPaid = true;
        await editor.PaymentSave;
        Assert.Contains(
            "(paid)",
            BoardRows(tournament).Single(r => r.EntrantName == first.EntrantName).Payout);

        first.IsPaid = false;
        await editor.PaymentSave;

        // The board reads the record's state, not the amount alone: a taken-back tick is not "(paid)".
        Assert.DoesNotContain(
            "(paid)",
            BoardRows(tournament).Single(r => r.EntrantName == first.EntrantName).Payout);
    }

    /// <summary>The shared Prize Payouts rows the board and the Display window show.</summary>
    private static List<PrizePayoutRowViewModel> BoardRows(Tournament tournament) =>
        PrizePayoutService.ComputePayouts(tournament)
            .Select(row => new PrizePayoutRowViewModel(row))
            .ToList();

    [Fact]
    public async Task APaidPlaceIsStillNamed_AfterTheFeeAndThePlacesChange()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        var first = editor!.Payments[0];
        first.IsPaid = true;
        await editor.PaymentSave;
        var paidAmount = first.Amount;

        // A bigger fee raises every place, but the money already handed over stays on the entrant.
        editor.EntryFee = 20m;
        await viewModel.SaveMoneySettingsAsync(editor);

        Assert.True(editor.Payments[0].IsPaid);
        Assert.True(editor.Payments[0].Amount > paidAmount);
        Assert.Equal(paidAmount, editor.Payments[0].Entrant.PrizePaid);
        Assert.Contains("Recorded as paid", editor.WarningText);
        Assert.Contains("1st place", editor.WarningText);
    }

    [Fact]
    public async Task AFeeChangeShowsTheRecordedAmountBesideTheNewAmount()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);
        var first = editor!.Payments[0];
        Assert.Equal(string.Empty, first.RecordedAmountDisplay);   // nothing recorded yet

        first.IsPaid = true;
        await editor.PaymentSave;
        Assert.Equal(string.Empty, first.RecordedAmountDisplay);   // recorded and owing agree

        // A bigger fee raises every place; the money already handed over stays where it was.
        editor.EntryFee = 20m;
        await viewModel.SaveMoneySettingsAsync(editor);

        // The row shows what the place pays now, and the short line names what was really paid, so
        // the shortfall reads without looking through the paid note.
        Assert.Equal(48m, editor.Payments[0].Amount);
        Assert.Equal(24m, editor.Payments[0].RecordedAmount);
        Assert.True(editor.Payments[0].AmountDiffers);
        Assert.Equal(
            $"recorded {24m:C0}, now {48m:C0}",
            editor.Payments[0].RecordedAmountDisplay);
        Assert.Equal(string.Empty, editor.Payments[1].RecordedAmountDisplay);   // no record, no line
    }

    [Fact]
    public void StillToPay_NamesTheUnpaidPlacesAndTheUnpaidEntryFees()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);   // pays 1st $24, 2nd $12, 3rd $4
        tournament.Entrants[0].EntryFeePaid = 10m;       // one fee of four is in hand
        var editor = new TournamentMoneyViewModel(tournament);

        Assert.True(editor.HasStillToPay);
        Assert.Equal(40m, editor.UnpaidPrizes);          // nothing handed out yet
        Assert.Equal(30m, editor.UnpaidEntryFees);       // three of four fees short
        Assert.Equal(3, editor.UnpaidEntryFeeCount);
        Assert.Equal(70m, editor.StillToPayTotal);
        Assert.Contains("Still to pay", editor.StillToPayDisplay);
        Assert.Contains($"1st place ({24m:C0})", editor.StillToPayDisplay);
        Assert.Contains($"2nd place ({12m:C0})", editor.StillToPayDisplay);
        Assert.Contains($"3rd place ({4m:C0})", editor.StillToPayDisplay);
        Assert.Contains($"{30m:C0} in entry fees from 3 entrants", editor.StillToPayDisplay);
        Assert.Contains($"{70m:C0} in all", editor.StillToPayDisplay);
    }

    [Fact]
    public async Task TheStillToPayLine_FollowsTheTicksAndTheNewFee()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);

        // Every fee is taken: only the three prizes are still to pay.
        foreach (var entrant in editor!.Tournament.Entrants)
        {
            entrant.EntryFeePaid = editor.EntryFee;
        }

        editor.RefreshPayments();
        Assert.Equal(0m, editor.UnpaidEntryFees);
        Assert.DoesNotContain("entry fees", editor.StillToPayDisplay);
        Assert.Contains("Still to pay", editor.StillToPayDisplay);

        // Ticking a place takes its prize off the line at once.
        editor.Payments[0].IsPaid = true;
        await editor.PaymentSave;
        Assert.Equal(16m, editor.UnpaidPrizes);        // 2nd $12 and 3rd $4
        Assert.DoesNotContain("1st place", editor.StillToPayDisplay);
        Assert.Contains($"2nd place ({12m:C0})", editor.StillToPayDisplay);

        // Unticking it puts the prize back, because the tick no longer stands.
        editor.Payments[0].IsPaid = false;
        await editor.PaymentSave;
        Assert.Equal(40m, editor.UnpaidPrizes);
        Assert.Contains($"1st place ({24m:C0})", editor.StillToPayDisplay);

        // A bigger fee raises what is still to collect: each of the four is $5 short of $15.
        editor.EntryFee = 15m;
        Assert.Equal(20m, editor.UnpaidEntryFees);
        Assert.Contains($"{20m:C0} in entry fees from 4 entrants", editor.StillToPayDisplay);

        // Nothing owed: the line hides.
        foreach (var entrant in editor.Tournament.Entrants)
        {
            entrant.EntryFeePaid = 15m;
        }

        foreach (var payment in editor.Payments)
        {
            payment.IsPaid = true;
        }

        await editor.PaymentSave;
        Assert.False(editor.HasStillToPay);
        Assert.Equal(string.Empty, editor.StillToPayDisplay);
    }

    [Fact]
    public void AnEliminationBracketHasNoPaidPlacesUntilItsFinalIsPlayed()
    {
        using var ctx = NewContext();
        var tournament = NewBracketTournament(ctx);
        tournament.Status = TournamentStatus.InProgress;
        ctx.SaveChanges();
        var editor = new TournamentMoneyViewModel(tournament);

        Assert.False(editor.HasPayments);
        Assert.True(editor.ShowPaymentsHint);
        Assert.Contains("No place pays a prize yet", editor.PaymentsHint);
        Assert.False(editor.HasWarning);

        // No place pays yet, so the line only carries the entry fees: four at $10, none taken.
        Assert.Equal(40m, editor.UnpaidEntryFees);
        Assert.Equal($"Still to pay: {40m:C0} in entry fees from 4 entrants.", editor.StillToPayDisplay);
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

    [Fact]
    public async Task TheCancelButton_SaysClose_OnceATickHasBeenSaved()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        await ctx.SaveChangesAsync();
        var viewModel = NewViewModel(ctx);
        await viewModel.State.SelectTournamentAsync(tournament.Id);

        var editor = await viewModel.BeginMoneyEditAsync();
        Assert.NotNull(editor);

        // Nothing has been saved yet, so Cancel would really cancel the typed fee and places.
        Assert.False(editor!.HasSavedTick);
        Assert.Equal("Cancel", editor.CloseButtonLabel);
        Assert.Equal(string.Empty, editor.TicksSavedNote);

        // A tick is written at once: from here on the button can only close the window.
        editor.Payments[0].IsPaid = true;
        await editor.PaymentSave;
        Assert.True(editor.HasSavedTick);
        Assert.Equal("Close", editor.CloseButtonLabel);
        Assert.Contains("saved the moment", editor.TicksSavedNote);
        Assert.Contains("Close keeps it", editor.TicksSavedNote);

        // A taken-back tick was still saved, so the window keeps saying Close.
        editor.Payments[0].IsPaid = false;
        await editor.PaymentSave;
        Assert.True(editor.HasSavedTick);
        Assert.Equal("Close", editor.CloseButtonLabel);
    }

    [Fact]
    public void AWindowOpenedOnAnAlreadyPaidPlace_SaysCloseAtOnce()
    {
        using var ctx = NewContext();
        var tournament = NewRoundRobinTournament(ctx);
        tournament.Entrants[0].PrizePaid = 24m;
        tournament.Entrants[0].PrizePaidAtUtc = DateTime.UtcNow;
        var editor = new TournamentMoneyViewModel(tournament);

        Assert.True(editor.HasSavedTick);
        Assert.Equal("Close", editor.CloseButtonLabel);
        Assert.NotEqual(string.Empty, editor.TicksSavedNote);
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
