using System;
using System.Threading.Tasks;
using System.Windows;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App;

/// <summary>
/// Modal data check, opened from the Backups window because it looks after the whole database rather
/// than the tournament on one tab. The view model reads and repairs; this class owns the confirmation
/// and the theme's title bar.
/// </summary>
public partial class DataCheckWindow : Window
{
    private readonly DataCheckViewModel _viewModel;

    public DataCheckWindow(DataCheckViewModel viewModel, ThemeService themeService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        SourceInitialized += (_, _) => themeService.ApplyTitleBar(this);
        Loaded += async (_, _) => await _viewModel.CheckAsync();
    }

    private async void CheckButton_OnClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.CheckAsync();
    }

    private async void RepairButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.HasIssues)
        {
            return;
        }

        var count = _viewModel.Issues.Count;
        var confirm = MessageBox.Show(
            $"Repair {count} {(count == 1 ? "problem" : "problems")}?{Environment.NewLine}{Environment.NewLine}" +
            "A table pick is released from a match, a finished match is reopened so it waits for its feeder, " +
            "and a tournament status is set to match its matches. Scores and names are not changed. " +
            "A backup is saved first, and the window names the file.",
            "Repair data",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        await _viewModel.RepairAllAsync();
    }

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();
}
