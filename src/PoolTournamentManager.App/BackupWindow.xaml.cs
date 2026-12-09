using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App;

/// <summary>
/// Modal backup manager, opened from the app header. The view model does the file work; this class
/// owns the confirmation/error dialogs and the restart after a restore, and colors its title bar to
/// match the active theme like the other dialogs.
/// </summary>
public partial class BackupWindow : Window
{
    private readonly BackupsViewModel _viewModel;
    private readonly ThemeService _themeService;

    public BackupWindow(BackupsViewModel viewModel, ThemeService themeService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _themeService = themeService;
        DataContext = viewModel;
        SourceInitialized += (_, _) => themeService.ApplyTitleBar(this);
    }

    private void RestoreButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedBackup is not { } backup)
        {
            return;
        }

        var confirm = MessageBox.Show(
            $"Replace your current players and tournaments with the backup from {backup.CreatedDisplay}?\r\n\r\n" +
            "A safety copy of the current data is taken first, and the app will close so the restored data can be loaded.",
            "Restore backup",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _viewModel.RestoreSelected();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"That backup could not be restored:\r\n\r\n{ex.Message}",
                "Restore backup",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        MessageBox.Show(
            "Backup restored. Pool Tournament Manager will close now — reopen it to use the restored data.",
            "Restore backup",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
        Application.Current.Shutdown();
    }

    private void CopyElsewhereButton_OnClick(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Choose a folder for the copy",
            Multiselect = false,
        };
        if (picker.ShowDialog(this) != true)
        {
            return;
        }

        _viewModel.CopySelectedTo(picker.FolderName);
    }

    private void DataCheckButton_OnClick(object sender, RoutedEventArgs e)
    {
        var window = new DataCheckWindow(new DataCheckViewModel(), _themeService) { Owner = this };
        window.ShowDialog();
    }

    private void OpenFolderButton_OnClick(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_viewModel.BackupFolder);
        Process.Start(new ProcessStartInfo(_viewModel.BackupFolder) { UseShellExecute = true });
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();
}
