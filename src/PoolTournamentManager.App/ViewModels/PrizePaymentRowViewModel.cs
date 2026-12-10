using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// One funded place on the money window's "prizes paid" list: the place, who holds it and what it pays
/// now. Ticking Paid records that this entrant has had that money - the record is written on the
/// entrant, so a later correction to a result does not invent or erase a payment that was really made.
/// Unticking keeps the record and marks it taken back, so a mis-click cannot erase a hand-out.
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
    /// True while this place's prize is recorded as handed over. Ticking writes the amount it pays now
    /// onto the entrant with the time; unticking keeps both and marks the record taken back, so the
    /// hand-out is never erased by a mis-click.
    /// </summary>
    public bool IsPaid
    {
        get => Entrant.IsPrizePaid;
        set
        {
            if (value == IsPaid)
            {
                return;
            }

            if (value)
            {
                Entrant.PrizePaid = Amount;
                Entrant.PrizePaidAtUtc = DateTime.UtcNow;
                Entrant.PrizePaidClearedAtUtc = null;
            }
            else
            {
                // The money really was handed over, so only the record's state changes: the amount and
                // the date stay, and the note says when the tick was taken back.
                Entrant.PrizePaidClearedAtUtc = DateTime.UtcNow;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(HasRecord));
            OnPropertyChanged(nameof(PaidDisplay));
            OnPropertyChanged(nameof(AmountDiffers));
            OnPropertyChanged(nameof(RecordedAmountDisplay));
            PaidChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The tick box's name for a screen reader: the place, the person and the amount, so a listener
    /// knows which hand-out the box records without seeing the row. The ticked state is read by the
    /// reader itself, so it is not repeated here.
    /// </summary>
    public string PaidTickName => $"Prize paid to {EntrantName} for {PlaceLabel}, {AmountDisplay}";

    /// <summary>True once a payment has been recorded, whether it still stands or was taken back.</summary>
    public bool HasRecord => Entrant.PrizePaid > 0m;

    /// <summary>
    /// "1st place (Ann Lee, $100), paid 12/9/2026 8:30 PM" while the record stands, the same line
    /// with "- tick cleared 12/9/2026 8:40 PM" once it was taken back, and empty while nothing was
    /// ever recorded. The time is shown because two prizes paid in one evening share a date.
    /// </summary>
    public string PaidDisplay
    {
        get
        {
            if (!HasRecord)
            {
                return string.Empty;
            }

            var record = $"{PlaceLabel} ({EntrantName}, {Entrant.PrizePaid:C0}), paid {PaidOnDisplay}";
            return IsPaid ? record : $"{record} - tick cleared {ClearedOnDisplay}";
        }
    }

    /// <summary>What was really handed over, which stays on the person when the money changes.</summary>
    public decimal RecordedAmount => Entrant.PrizePaid;

    /// <summary>True when a record exists and the place pays a different amount now.</summary>
    public bool AmountDiffers => HasRecord && Entrant.PrizePaid != Amount;

    /// <summary>
    /// "recorded $24, now $30" when a fee or place change moved the amount after the money was handed
    /// over, so the shortfall reads at a glance; empty while the two amounts agree or nothing was
    /// recorded. The difference is not paid by itself - the record only says what was given.
    /// </summary>
    public string RecordedAmountDisplay => AmountDiffers
        ? $"recorded {Entrant.PrizePaid:C0}, now {AmountDisplay}"
        : string.Empty;

    /// <summary>The day and time the money was recorded as handed over, in the local short date and
    /// time format.</summary>
    public string PaidOnDisplay => Entrant.PrizePaidAtUtc is { } paidAt
        ? paidAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
        : string.Empty;

    /// <summary>The day and time the tick was taken back, in the local short date and time format.</summary>
    public string ClearedOnDisplay => Entrant.PrizePaidClearedAtUtc is { } clearedAt
        ? clearedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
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
