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
