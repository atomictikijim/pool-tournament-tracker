using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// One line of the Tournament tab's entry roster: who is in the field, what they have paid, and whether
/// they are still in it. The roster is the only place an entrant - rather than a match - is acted on,
/// so this is where a withdrawal starts and where an entry fee is marked collected.
/// </summary>
public class EntrantRosterRowViewModel : ObservableObject
{
    private readonly decimal _entryFee;
    private readonly bool _canWithdraw;

    public EntrantRosterRowViewModel(TournamentEntrant entrant, decimal entryFee, bool canWithdraw)
    {
        Entrant = entrant;
        _entryFee = entryFee;
        _canWithdraw = canWithdraw;
    }

    public TournamentEntrant Entrant { get; }

    public string DisplayName => Entrant.DisplayName;

    /// <summary>"#3" for a seeded entrant, blank for an unseeded one.</summary>
    public string SeedLabel => Entrant.SeedNumber is { } seed ? $"#{seed}" : string.Empty;

    public string FeeDisplay => _entryFee.ToString("C0");

    /// <summary>True while the tournament is locked - its record, money included, may not change.
    /// Set by the roster rebuild from <see cref="Tournament.IsLocked"/>.</summary>
    public bool IsLocked { get; init; }

    /// <summary>
    /// True once the entry fee has been collected. Ticking the box writes the tournament's full fee onto
    /// the entrant and tells the view model to save it and re-read the money totals; unticking puts it
    /// back to nothing. The write is on the entrant, so it survives a reload even before the save lands.
    /// </summary>
    public bool IsPaid
    {
        get => Entrant.EntryFeePaid > 0;
        set
        {
            if (IsLocked)
            {
                // A stale click can still reach a box the rebuild has not repainted yet; putting
                // the property back is what un-ticks it instead of writing the fee anyway.
                OnPropertyChanged();
                return;
            }

            var amount = value ? _entryFee : 0m;
            if (Entrant.EntryFeePaid == amount)
            {
                return;
            }

            Entrant.EntryFeePaid = amount;
            OnPropertyChanged();
            PaidChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>A free tournament has nothing to collect, so its Paid box is disabled. A locked
    /// tournament disables it too: the record is final.</summary>
    public bool CanMarkPaid => _entryFee > 0 && !IsLocked;

    public bool IsWithdrawn => Entrant.IsWithdrawn;

    /// <summary>True while this entrant can still be withdrawn: the format has matches, the event is
    /// still open, and they haven't already gone.</summary>
    public bool CanWithdraw => _canWithdraw && !IsWithdrawn;

    /// <summary>True for a double-elimination entrant still waiting for the field to reach the next
    /// power of two - they are entered and paid, but not in the bracket yet.</summary>
    public bool IsWaitlisted => Entrant.IsWaitlisted;

    /// <summary>Raised after a Paid tick has been written onto the entrant, so the view model can save it.</summary>
    public event EventHandler? PaidChanged;
}
