using System.Windows;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App;

/// <summary>
/// Modal window for a tournament's money - entry fee, host cut and paid places - usable while the
/// event is running or after it has finished. Saving writes only these values; the caller then
/// refreshes the board (see TournamentViewModel.SaveMoneySettingsAsync).
/// </summary>
public partial class TournamentMoneyWindow : Window
{
    public TournamentMoneyWindow(TournamentMoneyViewModel viewModel, ThemeService themeService)
    {
        InitializeComponent();
        DataContext = viewModel;
        SourceInitialized += (_, _) => themeService.ApplyTitleBar(this);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is TournamentMoneyViewModel { CanSave: true })
        {
            DialogResult = true;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
