using System.Windows;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App;

/// <summary>
/// Modal window that joins two roster rows for one person. The window is the confirmation: it names
/// both rows and says what moves, so a merge is never one unremarked click.
/// </summary>
public partial class PlayerMergeWindow : Window
{
    public PlayerMergeWindow(PlayerMergeViewModel viewModel, ThemeService themeService)
    {
        InitializeComponent();
        DataContext = viewModel;
        SourceInitialized += (_, _) => themeService.ApplyTitleBar(this);
    }

    private void Merge_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is PlayerMergeViewModel { CanMerge: true })
        {
            DialogResult = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
