using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Display window calls the round the board is up to live and counts down to that round's
/// sudden-death time. The round is worked out from the matches (the first printed stage with one
/// still to play), and once the round's normal time limit has run out the board flags every match in
/// it that is still unfinished.
/// </summary>
public class LiveRoundDisplayTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-liveround-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public LiveRoundDisplayTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private static async Task<(TournamentViewModel tournament, TournamentStateService state)> BuildAsync(
        PoolTournamentDbContext ctx, TournamentFormat format, int entrants, Func<DateTime>? now = null)
    {
        var tournamentRepo = new TournamentRepository(ctx);
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        var vm = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state, now: now);

        for (var i = 1; i <= entrants; i++)
        {
            await playerRepo.AddAsync(new Player { FirstName = $"P{i:00}", LastName = "Live" });
        }

        await vm.InitializeAsync();
        vm.NewTournamentName = "Live Round Display";
        vm.NewTournamentFormat = format;
        vm.NewTournamentTableCount = 4;
        foreach (var candidate in vm.EntrantCandidates.Take(entrants))
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);
        return (vm, state);
    }

    private static void PublishRound(
        Tournament tournament, BracketSide side, int roundNumber, DateTime startsAt, int suddenDeathMinutes)
    {
        tournament.SuddenDeathMinutes = suddenDeathMinutes;
        tournament.RoundSchedule.Add(new RoundScheduleEntry
        {
            TournamentId = tournament.Id,
            Side = side,
            RoundNumber = roundNumber,
            StartsAtLocal = startsAt
        });
    }

    [Fact]
    public async Task TheDisplayCountsDownTheLiveRoundsSuddenDeathTime()
    {
        using var ctx = NewContext();
        var (_, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8);

        var tournament = state.ActiveTournament!;
        PublishRound(tournament, BracketSide.Winners, 1,
            new DateTime(2026, 3, 14, 9, 0, 0), RoundScheduleService.EightBallSuddenDeathMinutes);

        var now = new DateTime(2026, 3, 14, 9, 30, 0);
        var display = new DisplayWindowViewModel(state, () => now);
        state.RebuildRounds();

        Assert.True(display.HasLiveRound);
        Assert.Equal("Tournament Start", display.LiveRoundTitle);
        Assert.Contains("9:00 AM", display.LiveRoundScheduleLine);
        Assert.Contains("12:45 PM", display.LiveRoundScheduleLine);
        Assert.Equal("3:15:00", display.LiveRoundCountdown);
        Assert.Equal("until sudden death", display.LiveRoundCountdownCaption);
        Assert.False(display.IsLiveRoundSuddenDeath);
        Assert.All(display.Bracket.Boxes, box => Assert.False(box.IsSuddenDeath));
    }

    [Fact]
    public async Task ARoundWhoseStartIsStillAheadWaitsForItsStart()
    {
        using var ctx = NewContext();
        var (_, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8);

        var tournament = state.ActiveTournament!;
        PublishRound(tournament, BracketSide.Winners, 1,
            new DateTime(2026, 3, 14, 9, 0, 0), RoundScheduleService.EightBallSuddenDeathMinutes);

        var now = new DateTime(2026, 3, 14, 8, 0, 0);
        var display = new DisplayWindowViewModel(state, () => now);
        state.RebuildRounds();

        Assert.True(display.HasLiveRound);
        Assert.True(display.IsLiveRoundWaiting);
        Assert.Equal("Waiting for start", display.LiveRoundCountdown);
        Assert.Equal("official start 3/14 9:00 AM", display.LiveRoundCountdownCaption);
        Assert.False(display.IsLiveRoundSuddenDeath);
        Assert.All(display.Bracket.Boxes, box => Assert.False(box.IsSuddenDeath));
    }

    [Fact]
    public void TheWaitingStateEndsTheMomentTheOfficialStartArrives()
    {
        var start = new DateTime(2026, 3, 14, 9, 0, 0);
        var summary = new LiveRoundSummary(
            "Tournament Start", start, start.AddMinutes(RoundScheduleService.EightBallSuddenDeathMinutes), Array.Empty<Guid>());

        var before = start.AddMinutes(-1);
        Assert.True(summary.IsWaitingForStart(before));
        Assert.Equal("Waiting for start", summary.CountdownDisplay(before));
        Assert.Equal("official start 3/14 9:00 AM", summary.CountdownCaption(before));
        Assert.False(summary.IsSuddenDeath(before));

        Assert.False(summary.IsWaitingForStart(start));
        Assert.Equal("3:45:00", summary.CountdownDisplay(start));
        Assert.Equal("until sudden death", summary.CountdownCaption(start));
    }

    [Fact]
    public async Task TheLastTenMinutesBeforeSuddenDeathShowAWarningBanner()
    {
        using var ctx = NewContext();
        var (_, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8);

        var now = new DateTime(2026, 3, 14, 13, 0, 0);
        var tournament = state.ActiveTournament!;
        // The limit is 225 minutes: a start 200 minutes ago leaves 25 minutes to sudden death.
        PublishRound(tournament, BracketSide.Winners, 1,
            now.AddMinutes(-200), RoundScheduleService.EightBallSuddenDeathMinutes);

        var display = new DisplayWindowViewModel(state, () => now);
        state.RebuildRounds();

        Assert.False(display.IsLiveRoundApproachingSuddenDeath);
        Assert.Equal(string.Empty, display.LiveRoundWarningText);

        // Seven minutes to sudden death: inside the ten-minute warning window.
        tournament.RoundSchedule.Single().StartsAtLocal = now.AddMinutes(-218);
        display.RefreshLiveRound();

        Assert.True(display.IsLiveRoundApproachingSuddenDeath);
        Assert.Equal("sudden death in 7:00", display.LiveRoundWarningText);
        Assert.False(display.IsLiveRoundSuddenDeath);

        // At the deadline the banner yields to the red sudden-death state.
        now = now.AddMinutes(8);
        display.RefreshLiveRound();

        Assert.False(display.IsLiveRoundApproachingSuddenDeath);
        Assert.Equal(string.Empty, display.LiveRoundWarningText);
        Assert.True(display.IsLiveRoundSuddenDeath);
    }

    [Fact]
    public void TheWarningWindowIsTheLastTenMinutesOfTheRoundsLimit()
    {
        var suddenDeath = new DateTime(2026, 3, 14, 12, 45, 0);
        var summary = new LiveRoundSummary(
            "Tournament Start", suddenDeath.AddMinutes(-225), suddenDeath, Array.Empty<Guid>());

        Assert.False(summary.IsApproachingSuddenDeath(suddenDeath.AddMinutes(-10).AddSeconds(-1)));
        Assert.True(summary.IsApproachingSuddenDeath(suddenDeath.AddMinutes(-10)));
        Assert.Equal("sudden death in 10:00", summary.WarningText(suddenDeath.AddMinutes(-10)));
        Assert.Equal("sudden death in 1:00", summary.WarningText(suddenDeath.AddMinutes(-1)));

        Assert.False(summary.IsApproachingSuddenDeath(suddenDeath));
        Assert.Equal(string.Empty, summary.WarningText(suddenDeath));

        // A limit shorter than the warning window must not warn before the round has begun.
        var shortLimit = new LiveRoundSummary(
            "Tournament Start", suddenDeath.AddMinutes(-5), suddenDeath, Array.Empty<Guid>());
        Assert.True(shortLimit.IsWaitingForStart(suddenDeath.AddMinutes(-10)));
        Assert.False(shortLimit.IsApproachingSuddenDeath(suddenDeath.AddMinutes(-10)));
    }

    [Fact]
    public async Task PastTheDeadline_TheCountdownTurnsRedAndTheUnfinishedMatchesAreFlagged()
    {
        using var ctx = NewContext();
        var (_, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8);

        var tournament = state.ActiveTournament!;
        PublishRound(tournament, BracketSide.Winners, 1,
            new DateTime(2026, 3, 14, 9, 0, 0), RoundScheduleService.EightBallSuddenDeathMinutes);

        var now = new DateTime(2026, 3, 14, 9, 30, 0);
        var display = new DisplayWindowViewModel(state, () => now);
        state.RebuildRounds();

        // 12:45 PM has passed and round 1's matches are all still unplayed.
        now = new DateTime(2026, 3, 14, 13, 0, 0);
        display.RefreshLiveRound();

        Assert.True(display.IsLiveRoundSuddenDeath);
        Assert.Equal("SUDDEN DEATH", display.LiveRoundCountdown);
        Assert.Equal("time limit reached", display.LiveRoundCountdownCaption);

        var liveNodeIds = state.Rounds
            .Single(r => r.Side == BracketSide.Winners && r.RoundNumber == 1)
            .Matches
            .Select(m => m.NodeId)
            .OfType<Guid>()
            .ToHashSet();
        var flagged = display.Bracket.Boxes
            .Where(b => b.IsSuddenDeath)
            .Select(b => b.Match.NodeId)
            .OfType<Guid>()
            .ToHashSet();

        Assert.NotEmpty(flagged);
        Assert.True(flagged.SetEquals(liveNodeIds),
            "Exactly the live round's unfinished matches should carry the sudden-death flag.");
    }

    [Fact]
    public async Task AFormatWithNoRoundScheduleHasNoLiveRound()
    {
        using var ctx = NewContext();
        var (_, state) = await BuildAsync(ctx, TournamentFormat.SingleElimination, 4);

        var display = new DisplayWindowViewModel(state);

        Assert.False(display.HasLiveRound);
        Assert.False(display.IsLiveRoundSuddenDeath);
        Assert.Equal(string.Empty, display.LiveRoundTitle);
    }

    [Fact]
    public void ARoundWithoutAPublishedStartHasNoCountdown()
    {
        var summary = new LiveRoundSummary("Winners Round 2", StartsAtLocal: null, SuddenDeathAt: null, Array.Empty<Guid>());

        Assert.Equal("not published", summary.StartDisplay);
        Assert.Equal("—", summary.CountdownDisplay(new DateTime(2026, 3, 14, 9, 0, 0)));
        Assert.Equal("no sudden-death time published", summary.CountdownCaption(new DateTime(2026, 3, 14, 9, 0, 0)));
        Assert.False(summary.IsSuddenDeath(new DateTime(2026, 3, 14, 9, 0, 0)));
    }

    [Fact]
    public async Task TheTournamentTabCountsDownTheSameLiveRoundAsTheDisplay()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 13, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        var tournament = state.ActiveTournament!;
        // 200 minutes into a 225-minute limit: 25 minutes to sudden death, outside the warning window.
        PublishRound(tournament, BracketSide.Winners, 1,
            now.AddMinutes(-200), RoundScheduleService.EightBallSuddenDeathMinutes);
        state.RebuildRounds();

        Assert.True(vm.HasLiveRound);
        Assert.Equal("Tournament Start", vm.LiveRoundTitle);
        Assert.Contains("Sudden death", vm.LiveRoundScheduleLine);
        Assert.Equal("0:25:00", vm.LiveRoundCountdown);
        Assert.Equal("until sudden death", vm.LiveRoundCountdownCaption);
        Assert.False(vm.IsLiveRoundApproachingSuddenDeath);
        Assert.Equal(string.Empty, vm.LiveRoundWarningText);

        // Seven minutes to sudden death: the operator's tab shows the same warning strip as the Display.
        tournament.RoundSchedule.Single().StartsAtLocal = now.AddMinutes(-218);
        vm.RefreshLiveRound();

        Assert.True(vm.IsLiveRoundApproachingSuddenDeath);
        Assert.Equal("sudden death in 7:00", vm.LiveRoundWarningText);
        Assert.Equal("0:07:00", vm.LiveRoundCountdown);
        Assert.False(vm.IsLiveRoundSuddenDeath);
        Assert.All(vm.Bracket.Boxes, box => Assert.False(box.IsSuddenDeath));
    }

    [Fact]
    public async Task PastTheDeadlineTheTournamentTabTurnsRedAndFlagsTheUnfinishedMatches()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 13, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        var tournament = state.ActiveTournament!;
        PublishRound(tournament, BracketSide.Winners, 1,
            now.AddMinutes(-225), RoundScheduleService.EightBallSuddenDeathMinutes);
        state.RebuildRounds();
        vm.RefreshLiveRound();

        Assert.True(vm.IsLiveRoundSuddenDeath);
        Assert.Equal("SUDDEN DEATH", vm.LiveRoundCountdown);
        Assert.Equal("time limit reached", vm.LiveRoundCountdownCaption);
        Assert.False(vm.IsLiveRoundApproachingSuddenDeath);

        // The operator's own board carries the same flags as the Display's: exactly the live round's
        // unfinished matches, and nothing else.
        var liveNodeIds = state.Rounds
            .Single(r => r.Side == BracketSide.Winners && r.RoundNumber == 1)
            .Matches
            .Select(m => m.NodeId)
            .OfType<Guid>()
            .ToHashSet();
        var flagged = vm.Bracket.Boxes
            .Where(b => b.IsSuddenDeath)
            .Select(b => b.Match.NodeId)
            .OfType<Guid>()
            .ToHashSet();

        Assert.NotEmpty(flagged);
        Assert.True(flagged.SetEquals(liveNodeIds),
            "The operator's board should flag exactly the live round's unfinished matches.");
    }

    [Fact]
    public async Task TheDirectorCanPublishTheLiveRoundsStartFromTheTournamentTab()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 13, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        var tournament = state.ActiveTournament!;
        Assert.True(vm.HasLiveRound);
        Assert.Equal(string.Empty, vm.LiveRoundStartText);

        // Typed on the tab: the live round had no schedule entry, so one is created for its stage.
        vm.LiveRoundStartText = "3/14/2026 12:00 PM";
        await ((IAsyncRelayCommand)vm.SaveLiveRoundStartCommand).ExecuteAsync(null);

        var entry = Assert.Single(tournament.RoundSchedule);
        Assert.Equal(BracketSide.Winners, entry.Side);
        Assert.Equal(1, entry.RoundNumber);
        Assert.Equal(new DateTime(2026, 3, 14, 12, 0, 0), entry.StartsAtLocal);

        // A noon start plus the 225-minute 8-Ball limit is a 3:45 PM sudden death: 2:45 still to play.
        Assert.Equal("2:45:00", vm.LiveRoundCountdown);
        Assert.Contains("3:45 PM", vm.LiveRoundScheduleLine);
        Assert.False(vm.IsLiveRoundSuddenDeath);
        Assert.Contains("12:00 PM", vm.LiveRoundStartText);

        // Written through to the database, not just the tracked entity.
        using var reread = NewContext();
        var persisted = reread.RoundScheduleEntries.Single();
        Assert.Equal(tournament.Id, persisted.TournamentId);
        Assert.Equal(new DateTime(2026, 3, 14, 12, 0, 0), persisted.StartsAtLocal);
    }

    [Fact]
    public async Task AnUnparsableRoundStartIsRejectedAndNothingIsSaved()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 13, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        vm.LiveRoundStartText = "half past nine";
        await ((IAsyncRelayCommand)vm.SaveLiveRoundStartCommand).ExecuteAsync(null);

        Assert.Contains("not a valid date/time", vm.LiveRoundStartError);
        Assert.Empty(state.ActiveTournament!.RoundSchedule);

        using var reread = NewContext();
        Assert.Empty(reread.RoundScheduleEntries);
    }

    [Fact]
    public async Task ClearingTheRoundStartDropsTheCountdownBackToNotPublished()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 13, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        var tournament = state.ActiveTournament!;

        // Published through the editor first, so the entry exists in the database before it is cleared.
        vm.LiveRoundStartText = "3/14/2026 12:30 PM";
        await ((IAsyncRelayCommand)vm.SaveLiveRoundStartCommand).ExecuteAsync(null);
        Assert.Single(tournament.RoundSchedule);
        Assert.Equal("3:15:00", vm.LiveRoundCountdown);

        vm.LiveRoundStartText = string.Empty;
        await ((IAsyncRelayCommand)vm.SaveLiveRoundStartCommand).ExecuteAsync(null);

        Assert.Empty(tournament.RoundSchedule);
        Assert.Equal("—", vm.LiveRoundCountdown);
        Assert.Equal("no sudden-death time published", vm.LiveRoundCountdownCaption);

        using var reread = NewContext();
        Assert.Empty(reread.RoundScheduleEntries);
    }

    /// <summary>
    /// The panel's Round start box publishes onto whichever stage is live, so it has to keep working
    /// as the tournament advances through all six printed stages - not just the opening one. Each
    /// stage gets its own start, typed and saved through the panel, then checked against that stage's
    /// own schedule entry, and the whole ladder is played out with real reported results.
    /// </summary>
    [Fact]
    public async Task TheRoundStartCanBePublishedForEveryStageAsTheTournamentAdvances()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 9, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        var tournament = state.ActiveTournament!;
        var published = new List<(string Title, DateTime StartsAt)>();

        for (var guard = 0; guard < 40 && vm.Live.HasLiveRound; guard++)
        {
            var stage = vm.Live.LiveStage!;

            // Moving to a stage with no published start clears the box, so the previous round's
            // start cannot be saved onto this one by accident.
            if (published.Count > 0)
            {
                Assert.Equal(string.Empty, vm.LiveRoundStartText);
            }

            var startsAt = now.AddHours(published.Count + 1);
            var typed = startsAt.ToString("M/d/yyyy h:mm tt", System.Globalization.CultureInfo.CurrentCulture);

            vm.LiveRoundStartText = typed;
            await ((IAsyncRelayCommand)vm.SaveLiveRoundStartCommand).ExecuteAsync(null);

            Assert.Equal(string.Empty, vm.LiveRoundStartError);
            var entry = RoundScheduleService.FindFor(tournament.RoundSchedule, stage.Side, stage.RoundNumber);
            Assert.NotNull(entry);
            Assert.Equal(startsAt, entry!.StartsAtLocal);

            // The panel now shows the start it just published for this stage.
            Assert.Equal(stage.Title, vm.LiveRoundTitle);
            Assert.Contains(
                startsAt.ToString("h:mm tt", System.Globalization.CultureInfo.CurrentCulture),
                vm.LiveRoundScheduleLine);
            // ...and its sudden-death time is that start plus the round's normal limit.
            Assert.Contains(
                startsAt.AddMinutes(RoundScheduleService.EightBallSuddenDeathMinutes)
                    .ToString("h:mm tt", System.Globalization.CultureInfo.CurrentCulture),
                vm.LiveRoundScheduleLine);

            published.Add((stage.Title, startsAt));

            await PlayCurrentStageAsync(vm, stage);
        }

        // Every printed stage was live in turn, in the printed order.
        var stages = RoundScheduleService.StagesFor(TournamentFormat.ModifiedSingleElimination);
        Assert.Equal(stages.Select(s => s.Title), published.Select(p => p.Title));
        Assert.False(vm.Live.HasLiveRound);

        // One persisted entry per stage, each holding the start typed for that stage.
        using var reread = NewContext();
        var saved = reread.RoundScheduleEntries.Select(e => e.StartsAtLocal).OrderBy(d => d).ToList();
        Assert.Equal(published.Select(p => p.StartsAt).OrderBy(d => d).ToList(), saved);
    }

    /// <summary>
    /// The tab lists every round still ahead of the live one, so the whole printed schedule can be
    /// set before its rounds arrive: each row publishes onto that stage's own entry, leaving the live
    /// round's countdown alone, and a bad time is rejected on its own row.
    /// </summary>
    [Fact]
    public async Task EveryRoundAheadOfTheLiveOneCanBeScheduledFromTheTab()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 9, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        var tournament = state.ActiveTournament!;
        await PlayCurrentStageAsync(vm, vm.Live.LiveStage!);
        vm.RefreshLiveRound();

        Assert.Equal("Losers Round 1", vm.LiveRoundTitle);
        Assert.Equal(
            new[] { "Winners Round 2", "Losers Round 2", "Final Four", "Bracket Final" },
            vm.UpcomingRoundStarts.Select(r => r.Title));
        Assert.True(vm.HasUpcomingRoundStarts);

        // Publish the bracket final now, three rounds before it is played.
        var bracketFinal = vm.UpcomingRoundStarts.Single(r => r.Title == "Bracket Final");
        bracketFinal.StartText = "3/14/2026 6:00 PM";
        await bracketFinal.SaveCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, bracketFinal.Error);
        Assert.Contains("6:00 PM", bracketFinal.StartText);

        var entry = RoundScheduleService.FindFor(tournament.RoundSchedule, BracketSide.Final, 2);
        Assert.NotNull(entry);
        Assert.Equal(new DateTime(2026, 3, 14, 18, 0, 0), entry!.StartsAtLocal);

        // The live round has no start of its own yet, so its countdown is untouched by that save.
        Assert.Equal("—", vm.LiveRoundCountdown);
        Assert.False(vm.IsLiveRoundSuddenDeath);

        // Written through to the database against that stage alone.
        using (var reread = NewContext())
        {
            var persisted = Assert.Single(reread.RoundScheduleEntries);
            Assert.Equal(BracketSide.Final, persisted.Side);
            Assert.Equal(2, persisted.RoundNumber);
        }

        // A time that cannot be parsed stays on its own row and saves nothing.
        bracketFinal.StartText = "six o'clock";
        await bracketFinal.SaveCommand.ExecuteAsync(null);

        Assert.Contains("not a valid date/time", bracketFinal.Error);
        using var after = NewContext();
        Assert.Equal(new DateTime(2026, 3, 14, 18, 0, 0), Assert.Single(after.RoundScheduleEntries).StartsAtLocal);
    }

    /// <summary>
    /// The schedule can be filled in before the event starts at all: a tournament that has not played
    /// a match still lists every round after the opening one, and a start published there is saved.
    /// </summary>
    [Fact]
    public async Task ARoundsStartCanBePublishedBeforeTheTournamentStarts()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 9, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        Assert.Equal("Tournament Start", vm.LiveRoundTitle);
        Assert.Equal(5, vm.UpcomingRoundStarts.Count);

        var row = vm.UpcomingRoundStarts.Single(r => r.Title == "Bracket Final");
        row.StartText = "3/14/2026 6:00 PM";
        await row.SaveCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, row.Error);
        Assert.Contains("6:00 PM", row.StartText);

        var entry = RoundScheduleService.FindFor(state.ActiveTournament!.RoundSchedule, BracketSide.Final, 2);
        Assert.NotNull(entry);

        using var reread = NewContext();
        Assert.Equal(new DateTime(2026, 3, 14, 18, 0, 0), Assert.Single(reread.RoundScheduleEntries).StartsAtLocal);
    }

    /// <summary>
    /// Moving one round's published start takes the rounds after it with it, so a sheet laid out with
    /// fixed gaps between rounds keeps them - and the Display stops announcing the sudden-death times
    /// the later rounds used to run to.
    /// </summary>
    [Fact]
    public async Task MovingOneRoundsStartTakesTheLaterRoundsWithIt()
    {
        using var ctx = NewContext();
        var now = new DateTime(2026, 3, 14, 9, 0, 0);
        var (vm, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8, () => now);

        var tournament = state.ActiveTournament!;
        foreach (var (title, typed) in new[]
                 {
                     ("Losers Round 2", "3/14/2026 3:00 PM"),
                     ("Final Four", "3/14/2026 5:00 PM"),
                     ("Bracket Final", "3/14/2026 7:00 PM")
                 })
        {
            var row = vm.UpcomingRoundStarts.Single(r => r.Title == title);
            row.StartText = typed;
            await row.SaveCommand.ExecuteAsync(null);
            Assert.Equal(string.Empty, row.Error);
        }

        // The Display window's strip knows the evening as it was published.
        var display = new DisplayWindowViewModel(state, () => now);
        Assert.Contains("5:00 PM", display.RoundSchedule.Single(r => r.Title == "Final Four").StartDisplay);

        // Losers Round 2 slips an hour: the two rounds after it move with it, by the same hour.
        var losersRound2 = vm.UpcomingRoundStarts.Single(r => r.Title == "Losers Round 2");
        losersRound2.StartText = "3/14/2026 4:00 PM";
        await losersRound2.SaveCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, losersRound2.Error);
        Assert.Contains("4:00 PM", losersRound2.StartText);
        Assert.Contains("6:00 PM", vm.UpcomingRoundStarts.Single(r => r.Title == "Final Four").StartText);
        Assert.Contains("8:00 PM", vm.UpcomingRoundStarts.Single(r => r.Title == "Bracket Final").StartText);
        Assert.Contains("2 later rounds moved with it", vm.StatusMessage);

        // The live round is the Tournament Start, three rounds earlier, so its own panel is untouched.
        Assert.Equal(string.Empty, vm.LiveRoundStartText);
        Assert.Null(RoundScheduleService.FindFor(tournament.RoundSchedule, BracketSide.Losers, 1));

        // The Display re-read the sheet on the save, so its sudden-death times are the moved ones.
        var finalFour = display.RoundSchedule.Single(r => r.Title == "Final Four");
        Assert.Contains("6:00 PM", finalFour.StartDisplay);
        Assert.Contains("9:45 PM", finalFour.SuddenDeathDisplay);

        // Persisted, not just moved in memory.
        using var reread = NewContext();
        var saved = reread.RoundScheduleEntries.ToList();
        Assert.Equal(new DateTime(2026, 3, 14, 16, 0, 0),
            saved.Single(e => e.Side == BracketSide.Losers && e.RoundNumber == 2).StartsAtLocal);
        Assert.Equal(new DateTime(2026, 3, 14, 18, 0, 0),
            saved.Single(e => e.Side == BracketSide.Final && e.RoundNumber == 1).StartsAtLocal);
        Assert.Equal(new DateTime(2026, 3, 14, 20, 0, 0),
            saved.Single(e => e.Side == BracketSide.Final && e.RoundNumber == 2).StartsAtLocal);
    }

    /// <summary>
    /// Plays the live stage's own matches - and only its own, the way a director works a printed
    /// round - until the live round moves on. Later stages are deliberately left alone: finishing
    /// one of their matches early would skip the stage past without it ever being live.
    /// </summary>
    private static async Task PlayCurrentStageAsync(TournamentViewModel vm, RoundStage stage)
    {
        for (var guard = 0; guard < 100; guard++)
        {
            if (vm.Live.LiveStage?.Title != stage.Title)
            {
                return;
            }

            var row = vm.State.Rounds
                .Where(r => r.Side == stage.Side && r.RoundNumber == stage.RoundNumber)
                .SelectMany(r => r.Matches)
                .FirstOrDefault(m => m.IsStartable);
            if (row is null)
            {
                Assert.Fail($"{stage.Title} is still live but none of its matches can be started.");
            }

            row.Match!.TableId ??= vm.State.ActiveTournament!.Tables[0].Id;
            await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row);
            row.Match.Player1Score = 5;
            row.Match.Player2Score = 1;
            await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(row);
        }

        Assert.Fail($"{stage.Title} did not play out within 100 matches.");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
