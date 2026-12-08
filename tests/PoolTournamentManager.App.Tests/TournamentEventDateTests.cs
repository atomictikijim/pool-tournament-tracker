using System.Globalization;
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
/// The event date typed on the Tournament Settings form: it is parsed in the user's own date format,
/// a nonsense value is refused with a message rather than silently dropped, and it reaches the
/// database on both create and save-settings. This is the date exports print, so "today" as a quiet
/// fallback would be worse than no date at all.
/// </summary>
public class TournamentEventDateTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-eventdate-vm-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() => new(
        new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public TournamentEventDateTests()
    {
        using var context = NewContext();
        context.Database.Migrate();
    }

    private sealed class Fixture : IDisposable
    {
        public required PoolTournamentDbContext Context { get; init; }
        public required TournamentRepository Repository { get; init; }
        public required TournamentViewModel ViewModel { get; init; }
        public void Dispose() => Context.Dispose();
    }

    private async Task<Fixture> NewViewModelAsync()
    {
        var context = NewContext();
        var repository = new TournamentRepository(context);
        var vm = new TournamentViewModel(
            repository, new PlayerRepository(context), new TeamRepository(context),
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), new TournamentStateService(repository));

        // The pickers are filled during InitializeAsync, so the players have to exist first.
        foreach (var fullName in new[] { "Alice Anderson", "Ben Baker" })
        {
            var parts = fullName.Split(' ');
            await new PlayerRepository(context).AddAsync(new Player { FirstName = parts[0], LastName = parts[1] });
        }

        await vm.InitializeAsync();
        return new Fixture { Context = context, Repository = repository, ViewModel = vm };
    }

    private static string Typed(DateOnly date) => date.ToString("d", CultureInfo.CurrentCulture);

    [Fact]
    public void Parsing_AcceptsTheUsersDateFormat_AndTreatsEmptyAsNotRecorded()
    {
        var typed = Typed(new DateOnly(2026, 12, 8));

        Assert.True(TournamentViewModel.TryParseEventDate(typed, out var date, out var error));
        Assert.Equal(new DateOnly(2026, 12, 8), date);
        Assert.Null(error);

        Assert.True(TournamentViewModel.TryParseEventDate("   ", out var empty, out _));
        Assert.Null(empty);

        // A year-first form is accepted too, so a date copied out of another tool still works.
        Assert.True(TournamentViewModel.TryParseEventDate("2026-12-08", out var iso, out _));
        Assert.Equal(new DateOnly(2026, 12, 8), iso);
    }

    [Fact]
    public void Parsing_RefusesNonsense_WithAMessageNamingWhatWasTyped()
    {
        Assert.False(TournamentViewModel.TryParseEventDate("next Tuesday-ish", out var date, out var error));
        Assert.Null(date);
        Assert.Contains("next Tuesday-ish", error);
    }

    [Fact]
    public async Task CreatingATournament_SavesTheTypedEventDate()
    {
        using var f = await NewViewModelAsync();
        f.ViewModel.NewTournamentName = "December night";
        f.ViewModel.NewTournamentEventDateText = Typed(new DateOnly(2026, 12, 8));
        f.ViewModel.NewTournamentTableCount = 1;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);

        var saved = (await f.Repository.GetAllAsync()).Single();
        Assert.Equal(new DateOnly(2026, 12, 8), saved.EventDate);
    }

    [Fact]
    public async Task CreatingATournament_WithANonsenseDate_IsRefusedRatherThanGuessed()
    {
        using var f = await NewViewModelAsync();
        f.ViewModel.NewTournamentName = "December night";
        f.ViewModel.NewTournamentEventDateText = "sometime in December";
        f.ViewModel.NewTournamentTableCount = 1;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);

        Assert.Empty(await f.Repository.GetAllAsync());
        Assert.Contains("is not a date", f.ViewModel.StatusMessage);
    }

    [Fact]
    public async Task EditingATournament_LoadsItsEventDate_AndSavesTheChange()
    {
        using var f = await NewViewModelAsync();
        f.ViewModel.NewTournamentName = "Moved night";
        f.ViewModel.NewTournamentEventDateText = Typed(new DateOnly(2026, 12, 8));
        f.ViewModel.NewTournamentTableCount = 1;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);

        var saved = (await f.Repository.GetAllAsync()).Single();
        f.ViewModel.BeginEditTournament(saved);
        Assert.Equal(Typed(new DateOnly(2026, 12, 8)), f.ViewModel.NewTournamentEventDateText);

        // The event slipped a week: the settings form has to write the new date, not just show it.
        f.ViewModel.NewTournamentEventDateText = Typed(new DateOnly(2026, 12, 15));
        await ((IAsyncRelayCommand)f.ViewModel.SaveTournamentSettingsCommand).ExecuteAsync(null);

        var reloaded = (await f.Repository.GetAllAsync()).Single();
        Assert.Equal(new DateOnly(2026, 12, 15), reloaded.EventDate);
    }

    [Fact]
    public async Task SelectingATournament_ShowsItsEventDateOnTheBoardField()
    {
        using var f = await NewViewModelAsync();
        f.ViewModel.NewTournamentName = "Board date";
        f.ViewModel.NewTournamentEventDateText = Typed(new DateOnly(2026, 12, 8));
        f.ViewModel.NewTournamentTableCount = 1;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);

        Assert.Equal(Typed(new DateOnly(2026, 12, 8)), f.ViewModel.ActiveTournamentEventDateText);
    }

    [Fact]
    public async Task ARunningTournament_CanHaveItsEventDateSet_WithoutRebuildingItsBracket()
    {
        using var f = await NewViewModelAsync();
        f.ViewModel.NewTournamentName = "Late date";
        f.ViewModel.NewTournamentEventDateText = string.Empty;
        f.ViewModel.NewTournamentTableCount = 1;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);

        var row = f.ViewModel.State.Rounds.Single().Matches.First(m => m.IsStartable);
        var tournament = f.ViewModel.State.ActiveTournament!;
        row.Match!.TableId = tournament.Tables[0].Id;
        await ((IAsyncRelayCommand)f.ViewModel.StartMatchCommand).ExecuteAsync(row);

        Assert.Equal(TournamentStatus.InProgress, tournament.Status);
        Assert.False(f.ViewModel.CanEditSelectedTournament);

        var matchIds = tournament.Matches.Select(m => m.Id).OrderBy(id => id).ToList();
        var nodeIds = tournament.Bracket!.Nodes.Select(n => n.Id).OrderBy(id => id).ToList();

        f.ViewModel.ActiveTournamentEventDateText = Typed(new DateOnly(2026, 12, 8));
        await ((IAsyncRelayCommand)f.ViewModel.SaveEventDateCommand).ExecuteAsync(null);

        Assert.Equal(new DateOnly(2026, 12, 8), tournament.EventDate);

        // Read it back from a fresh context: the date is really in the database...
        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(tournament.Id);
        Assert.Equal(new DateOnly(2026, 12, 8), reloaded!.EventDate);

        // ...and the bracket was never rebuilt: same matches, same nodes, and the match that was
        // running is still running.
        Assert.Equal(matchIds, reloaded.Matches.Select(m => m.Id).OrderBy(id => id).ToList());
        Assert.Equal(nodeIds, reloaded.Bracket!.Nodes.Select(n => n.Id).OrderBy(id => id).ToList());
        Assert.Contains(reloaded.Matches, m => m.Status == MatchStatus.InProgress);
    }

    [Fact]
    public async Task ACompletedTournament_CanStillHaveItsEventDateSet()
    {
        using var f = await NewViewModelAsync();
        f.ViewModel.NewTournamentName = "Finished date";
        f.ViewModel.NewTournamentEventDateText = string.Empty;
        f.ViewModel.NewTournamentTableCount = 1;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);

        var tournament = f.ViewModel.State.ActiveTournament!;
        tournament.Status = TournamentStatus.Completed;
        await f.Repository.SaveChangesAsync();

        f.ViewModel.ActiveTournamentEventDateText = Typed(new DateOnly(2026, 12, 8));
        await ((IAsyncRelayCommand)f.ViewModel.SaveEventDateCommand).ExecuteAsync(null);

        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(tournament.Id);
        Assert.Equal(new DateOnly(2026, 12, 8), reloaded!.EventDate);
        Assert.Equal(TournamentStatus.Completed, reloaded.Status);
    }

    [Fact]
    public async Task TheBoardDate_RefusesNonsense_AndLeavesTheStoredDateAlone()
    {
        using var f = await NewViewModelAsync();
        f.ViewModel.NewTournamentName = "Typo date";
        f.ViewModel.NewTournamentEventDateText = Typed(new DateOnly(2026, 12, 8));
        f.ViewModel.NewTournamentTableCount = 1;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);

        f.ViewModel.ActiveTournamentEventDateText = "next Tuesday-ish";
        await ((IAsyncRelayCommand)f.ViewModel.SaveEventDateCommand).ExecuteAsync(null);

        Assert.Contains("is not a date", f.ViewModel.StatusMessage);
        Assert.Equal(new DateOnly(2026, 12, 8), f.ViewModel.State.ActiveTournament!.EventDate);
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
