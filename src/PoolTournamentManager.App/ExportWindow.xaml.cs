using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App;

/// <summary>
/// Modal export dialog, opened from the Tournament tab. The view model owns the data and the file
/// writing; this class owns the save dialog, the error box and opening the finished page, and colors
/// its title bar to match the active theme like the other dialogs.
/// </summary>
public partial class ExportWindow : Window
{
    private readonly ExportViewModel _viewModel;

    public ExportWindow(ExportViewModel viewModel, ThemeService themeService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        SourceInitialized += (_, _) => themeService.ApplyTitleBar(this);
    }

    private void ExportButton_OnClick(object sender, RoutedEventArgs e)
    {
        var html = _viewModel.IsHtmlSelected;
        var dialog = new SaveFileDialog
        {
            Title = "Export tournament",
            FileName = _viewModel.DefaultFileName,
            DefaultExt = html ? ".html" : ".csv",
            Filter = html ? "Web page (*.html)|*.html" : "CSV file (*.csv)|*.csv",
            AddExtension = true,
            OverwritePrompt = true
        };

        // The page is usually going straight to print or to whoever keeps the league's records, so
        // start in Documents rather than wherever the app was last pointed.
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (Directory.Exists(documents))
        {
            dialog.InitialDirectory = documents;
        }

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        IReadOnlyList<string> written;
        try
        {
            written = _viewModel.Export(dialog.FileName);
        }
        catch (Exception ex)
        {
            // A locked file, a folder that isn't writable, a name that vanished between the dialog
            // and the write: stay open so the director can pick somewhere else.
            _viewModel.StatusMessage = $"That export could not be saved: {ex.Message}";
            MessageBox.Show(
                this,
                $"That export could not be saved:\r\n\r\n{ex.Message}",
                "Export tournament",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (written.Count == 0 || !_viewModel.OpenAfterExport || !html)
        {
            DialogResult = written.Count > 0;
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(written[0]) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            // The export itself succeeded; only the browser didn't open, which is not worth failing
            // the dialog over. Say so and close normally.
            _viewModel.StatusMessage = $"Exported {Path.GetFileName(written[0])}, but it could not be opened: {ex.Message}";
        }

        DialogResult = true;
    }

    private void CancelButton_OnClick(object sender, RoutedEventArgs e) => Close();
}
