using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>One listed problem: the words the window shows and the issue the repair applies.</summary>
public sealed class IntegrityIssueRow
{
    public IntegrityIssueRow(IntegrityIssue issue)
    {
        Issue = issue;
    }

    public IntegrityIssue Issue { get; }

    public string TournamentName => Issue.TournamentName;

    public string KindLabel => Issue.Kind switch
    {
        IntegrityIssueKind.TableDoubleBooked => "Table double-booked",
        IntegrityIssueKind.FeederUnfinished => "Feeder not finished",
        IntegrityIssueKind.StatusMismatch => "Status mismatch",
        _ => Issue.Kind.ToString(),
    };

    public string Description => Issue.Description;

    public string RepairLabel => Issue.RepairLabel;
}

/// <summary>
/// The Data check window's state. It reads every tournament without change tracking, lists what the
/// integrity rules find, and repairs each tournament in its own short-lived context: the tournament on
/// the board keeps its tracked rows, and a repair only saves what it actually changed. The window
/// owns the confirmation dialog; this stays testable against a temp database.
/// </summary>
public sealed partial class DataCheckViewModel : ObservableObject
{
    private readonly string _databasePath;

    public DataCheckViewModel(string? databasePath = null)
    {
        _databasePath = databasePath ?? PoolTournamentDbContextFactory.GetDefaultDatabasePath();
    }

    public ObservableCollection<IntegrityIssueRow> Issues { get; } = new();

    [ObservableProperty]
    private string _summary = "Checking…";

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private bool _isBusy;

    /// <summary>
    /// The copy taken before the last repair, or null when no repair ran (or its copy failed). The
    /// window shows this path, so undoing a wrong repair never needs the startup copy.
    /// </summary>
    [ObservableProperty]
    private string? _lastBackupPath;

    public bool HasIssues => Issues.Count > 0;

    public bool CanRepair => HasIssues && !IsBusy;

    public bool IsNotBusy => !IsBusy;

    public string DatabasePath => _databasePath;

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRepair));
        OnPropertyChanged(nameof(IsNotBusy));
    }

    /// <summary>Reads the database and lists every problem. A read failure is shown, never thrown.</summary>
    public Task CheckAsync() => CheckCoreAsync(note: null);

    private async Task CheckCoreAsync(string? note)
    {
        IsBusy = true;
        try
        {
            using var context = PoolTournamentDbContextFactory.Create(_databasePath);
            var repository = new TournamentRepository(context);
            var tournaments = await repository.GetIntegritySnapshotAsync();
            var issues = TournamentIntegrityService.CheckAll(tournaments);

            Issues.Clear();
            foreach (var issue in issues)
            {
                Issues.Add(new IntegrityIssueRow(issue));
            }

            OnPropertyChanged(nameof(HasIssues));
            OnPropertyChanged(nameof(CanRepair));

            var tournamentsWithIssues = issues.Select(issue => issue.TournamentId).Distinct().Count();
            var locked = tournaments.Count(tournament => tournament.IsLocked);

            Summary = issues.Count == 0
                ? "No problems found."
                : $"{issues.Count} {(issues.Count == 1 ? "problem" : "problems")} in "
                    + $"{tournamentsWithIssues} {(tournamentsWithIssues == 1 ? "tournament" : "tournaments")}.";

            var lockedNote = locked == 0
                ? null
                : $"{locked} {(locked == 1 ? "locked tournament was" : "locked tournaments were")} "
                    + "not checked - unlock one to check it.";
            StatusMessage = (note, lockedNote) switch
            {
                (null, null) => null,
                (null, _) => lockedNote,
                (_, null) => note,
                _ => $"{note} {lockedNote}",
            };
        }
        catch (Exception ex)
        {
            Issues.Clear();
            Summary = "The check could not be finished.";
            StatusMessage = ex.Message;
            OnPropertyChanged(nameof(HasIssues));
            OnPropertyChanged(nameof(CanRepair));
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Copies the database, then applies every listed repair, one tournament at a time in a fresh
    /// context, then checks again so the list shows what is left. A repair that no longer applies is
    /// counted as not repaired. No write happens unless the copy was taken: a wrong repair must be
    /// undoable straight away, not only through the copy the app made at startup.
    /// </summary>
    public async Task RepairAllAsync()
    {
        var issues = Issues.Select(row => row.Issue).ToList();
        if (issues.Count == 0)
        {
            return;
        }

        IsBusy = true;
        DatabaseBackupFile? backup = null;
        string? backupError = null;
        string note;
        try
        {
            try
            {
                // Kept out of the twelve-copy clean-up until the app closes: a wrong repair may only be
                // noticed an hour later, after the clean-up would have deleted its undo.
                backup = new DatabaseBackupService(_databasePath).CreateBackup(keepUntilAppCloses: true);
            }
            catch (Exception ex)
            {
                backupError = ex.Message;
            }

            if (backup is null)
            {
                note = backupError is null
                    ? "The repair did not run: there is no database to back up."
                    : $"The repair did not run: the backup could not be saved ({backupError})";
            }
            else
            {
                var repaired = 0;
                try
                {
                    foreach (var group in issues.GroupBy(issue => issue.TournamentId))
                    {
                        using var context = PoolTournamentDbContextFactory.Create(_databasePath);
                        var repository = new TournamentRepository(context);
                        var tournament = await repository.GetByIdAsync(group.Key);
                        if (tournament is null)
                        {
                            continue;
                        }

                        var changed = false;
                        foreach (var issue in group)
                        {
                            if (!TournamentIntegrityService.Repair(tournament, issue))
                            {
                                continue;
                            }

                            repaired++;
                            changed = true;
                        }

                        if (changed)
                        {
                            await repository.SaveChangesAsync();
                        }
                    }

                    note = repaired == issues.Count
                        ? $"Repaired {repaired} {(repaired == 1 ? "problem" : "problems")}."
                        : $"Repaired {repaired} of {issues.Count} problems; the rest could not be changed.";
                }
                catch (Exception ex)
                {
                    note = $"The repair stopped: {ex.Message}";
                }

                note = $"{note} A backup was saved before the repair: {backup.Path}.";
            }
        }
        finally
        {
            IsBusy = false;
        }

        LastBackupPath = backup?.Path;
        await CheckCoreAsync(note);
    }
}
