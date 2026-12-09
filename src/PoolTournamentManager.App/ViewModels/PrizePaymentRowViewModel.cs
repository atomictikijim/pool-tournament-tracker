using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// One funded place on the money window's "prizes paid" list: the place, who holds it and what it pays
/// now. Ticking Paid records that this entrant has had that money - the record is written on the
/// entrant, so a later correction to a result does not invent or erase a payment that was really made.
/// </summary>
public class PrizePaymentRowViewModel : ObservableObject
{
    public PrizePaymentRowViewModel(PrizePayoutRow row)
    {
        Entrant = row.Entrant;
        Amount = row.Payout;
        PlaceDisplay = row.PlaceRangeStart == row.PlaceRangeEnd
            ? Ordinal(row.PlaceRangeStart)
            : $"{Ordinal(row.PlaceRangeStart)}-{Ordinal(row.PlaceRangeEnd)} (tied)";
        PlaceLabel = row.PlaceRangeStart == row.PlaceRangeEnd
            ? $"{Ordinal(row.PlaceRangeStart)} place"
            : $"{Ordinal(row.PlaceRangeStart)}-{Ordinal(row.PlaceRangeEnd)} places";
    }

    public TournamentEntrant Entrant { get; }

    /// <summary>What this place pays with the settings that are saved now.</summary>
    public decimal Amount { get; }

    public string AmountDisplay => Amount.ToString("C0");

    /// <summary>"1st", or "3rd-4th (tied)" for a place range shared by tied entrants.</summary>
    public string PlaceDisplay { get; }

    /// <summary>"1st place", or "3rd-4th places" - the words the warning uses to name it.</summary>
    public string PlaceLabel { get; }

    public string EntrantName => Entrant.DisplayName;

    /// <summary>
    /// True once this place's prize is recorded as handed over. Ticking writes the amount it pays now
    /// onto the entrant with the time; unticking clears both.
    /// </summary>
    public bool IsPaid
    {
        get => Entrant.PrizePaid > 0;
        set
        {
            if (value == IsPaid)
            {
                return;
            }

            Entrant.PrizePaid = value ? Amount : 0m;
            Entrant.PrizePaidAtUtc = value ? DateTime.UtcNow : null;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PaidDisplay));
            PaidChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>"1st place (Ann Lee, $100), paid 12/9/2026", or empty while it is not paid.</summary>
    public string PaidDisplay => IsPaid
        ? $"{PlaceLabel} ({EntrantName}, {Entrant.PrizePaid:C0}), paid "
            + $"{Entrant.PrizePaidAtUtc?.ToLocalTime().ToString("d", System.Globalization.CultureInfo.CurrentCulture)}"
        : string.Empty;

    /// <summary>Raised after a tick has been written onto the entrant, so the window can save it.</summary>
    public event EventHandler? PaidChanged;

    private static string Ordinal(int place) => place switch
    {
        1 => "1st",
        2 => "2nd",
        3 => "3rd",
        _ => $"{place}th"
    };
}
