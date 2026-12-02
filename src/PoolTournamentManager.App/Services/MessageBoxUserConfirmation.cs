using System.Windows;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Asks through a native WPF message box. Defaults to "No" so that a stray Enter (or a closed box)
/// never confirms the action, which is what makes these prompts worth having.
/// </summary>
public sealed class MessageBoxUserConfirmation : IUserConfirmation
{
    public bool Confirm(string message, string title) =>
        MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            == MessageBoxResult.Yes;
}
