namespace PoolTournamentManager.App.Services;

/// <summary>
/// A yes/no question put to the user. Injected into view-models so their decisions can be verified
/// without a window or synthetic input (see TournamentViewModel's reopen confirmation); the WPF
/// implementation is <see cref="MessageBoxUserConfirmation"/>.
/// </summary>
public interface IUserConfirmation
{
    /// <summary>True when the user agrees. Implementations must return false when the user cancels
    /// or closes the prompt.</summary>
    bool Confirm(string message, string title);
}

/// <summary>
/// Agrees without asking - what a view-model falls back to when no prompt service was supplied
/// (headless tests, and any non-interactive caller such as a future batch import). A view-model
/// must never do anything destructive *because* of this: it is the absence of a question, not an
/// answer.
/// </summary>
public sealed class AcceptingUserConfirmation : IUserConfirmation
{
    public static readonly AcceptingUserConfirmation Instance = new();

    public bool Confirm(string message, string title) => true;
}
