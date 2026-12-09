using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// The Backups window's state: the timestamped copies on disk, which one is selected, and the two
/// actions. The window code-behind owns the confirmation dialogs and the restart after a restore,
/// so this stays a plain view model that can be unit tested against a temp folder.
/// </summary>
public partial class BackupsViewModel : ObservableObject
{
    private readonly DatabaseBackupService _service;

    public BackupsViewModel(DatabaseBackupService service)
    {
        _service = service;
        Refresh();
    }

    public ObservableCollection<DatabaseBackupFile> Backups { get; } = new();

    [ObservableProperty]
    private DatabaseBackupFile? _selectedBackup;

    /// <summary>Drives the Restore button's enabled state (nothing selected, nothing to restore).</summary>
    public bool HasSelection => SelectedBackup is not null;

    partial void OnSelectedBackupChanged(DatabaseBackupFile? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        TestSelectedCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty]
    private string? _statusMessage;

    public string DatabasePath => _service.DatabasePath;

    public string BackupFolder => _service.BackupDirectory;

    /// <summary>Reloads the list, keeping the same backup selected when it still exists.</summary>
    public void Refresh()
    {
        var selectedPath = SelectedBackup?.Path;
        Backups.Clear();
        foreach (var backup in _service.ListBackups())
        {
            Backups.Add(backup);
        }

        SelectedBackup = Backups.FirstOrDefault(b => b.Path == selectedPath) ?? Backups.FirstOrDefault();

        if (Backups.Count == 0)
        {
            StatusMessage = "No backups yet. One is made automatically each time the app starts.";
        }
    }

    [RelayCommand]
    private void BackupNow()
    {
        var backup = _service.CreateBackup();
        Refresh();
        StatusMessage = backup is null
            ? "There's no database to back up yet."
            : $"Backed up to {backup.FileName}.";
    }

    /// <summary>
    /// Opens the selected copy read-only and counts its rows. A copy that cannot be read is
    /// reported in the status line, not thrown: finding that out now is the point of the button.
    /// </summary>
    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void TestSelected()
    {
        if (SelectedBackup is null)
        {
            return;
        }

        try
        {
            StatusMessage = _service.TestBackup(SelectedBackup.Path).Summary;
        }
        catch (Exception ex)
        {
            StatusMessage = $"That copy could not be read: {ex.Message}";
        }
    }

    /// <summary>
    /// Writes the selected copy into a folder the user picked - a memory stick or a second drive -
    /// and says where it went and what it holds. The folder picker lives in the window, so this stays
    /// testable. A failure is reported in the status line, not thrown.
    /// </summary>
    public void CopySelectedTo(string destinationFolder)
    {
        if (SelectedBackup is null)
        {
            return;
        }

        try
        {
            var copy = _service.CopyBackupTo(SelectedBackup.Path, destinationFolder);
            StatusMessage = $"Saved a copy to {copy.Path}. {copy.Summary}"
                + (IsSameDriveAsData(copy.Path, _service.DatabasePath)
                    ? " That folder is on the same drive as your data, so a disk failure still takes both copies."
                    : string.Empty);
        }
        catch (Exception ex)
        {
            StatusMessage = $"The copy could not be saved: {ex.Message}";
        }
    }

    private static bool IsSameDriveAsData(string firstPath, string secondPath) => string.Equals(
        Path.GetPathRoot(Path.GetFullPath(firstPath)),
        Path.GetPathRoot(Path.GetFullPath(secondPath)),
        StringComparison.OrdinalIgnoreCase);

    /// <summary>Replaces the live database with the selected backup; throws if the file is bad.</summary>
    public void RestoreSelected()
    {
        if (SelectedBackup is null)
        {
            return;
        }

        var restored = SelectedBackup.FileName;
        _service.Restore(SelectedBackup.Path);
        Refresh();
        StatusMessage = $"Restored {restored}. A safety copy of the previous data is in the list.";
    }
}
