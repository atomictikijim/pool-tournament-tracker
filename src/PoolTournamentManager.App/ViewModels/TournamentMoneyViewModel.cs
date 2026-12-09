using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// State of the tournament money window: the entry fee, the host's cut and the paid places. These
/// three values can be changed while the event is running or after it has finished, because a late
/// entry or a printed hand-out often corrects them. Saving writes only the money - the field, the
/// tables, the bracket and every result stay exactly where they are, unlike the settings form's save
/// (see TournamentViewModel.SaveTournamentSettingsAsync).
/// </summary>
public sealed partial class TournamentMoneyViewModel : ObservableObject
{
    private readonly Tournament _tournament;
    private readonly Func<Task>? _savePayment;

    /// <param name="tournament">The tournament whose money is being edited.</param>
    /// <param name="savePayment">Writes a recorded prize payment at once, the moment its box is
    /// ticked - the same immediate save the roster's Paid tick uses. null in a test that only builds
    /// the words.</param>
    public TournamentMoneyViewModel(Tournament tournament, Func<Task>? savePayment = null)
    {
        _tournament = tournament;
        _savePayment = savePayment;
        _entryFee = tournament.EntryFee;
        _hostFeePercentage = tournament.HostFeePercentage;
        _payoutPlaceCount = Math.Max(0, tournament.PrizePlaces.Count);

        BuildPlaceRows();
        foreach (var place in tournament.PrizePlaces)
        {
            var row = Places.FirstOrDefault(p => p.Place == place.Place);
            if (row is not null)
            {
                row.Percentage = place.Percentage;
            }
        }

        BuildPaymentRows();
    }

    /// <summary>The tournament being edited - the window's save writes onto this row.</summary>
    public Tournament Tournament => _tournament;

    public string TournamentName => _tournament.Name;

    /// <summary>How many entrants the fee is charged to. A waitlisted entrant doesn't play, so their
    /// fee is not in this event's pot (see PrizePayoutService).</summary>
    public int EntrantCount => _tournament.Entrants.Count(e => !e.IsWaitlisted);

    /// <summary>One "1st place: __ %" row per paid place, the same rows the settings form uses.</summary>
    public ObservableCollection<PrizePlaceInputViewModel> Places { get; } = new();

    /// <summary>
    /// One row per place that pays money now, with a Paid tick: this is where a hand-out is recorded,
    /// so the warning below can name the places that already have money against them. Empty while no
    /// finishing order exists yet (an elimination bracket pays nothing until its final is played).
    /// </summary>
    public ObservableCollection<PrizePaymentRowViewModel> Payments { get; } = new();

    public bool HasPayments => Payments.Count > 0;

    /// <summary>Shown in place of the list when there is no place to pay yet.</summary>
    public string PaymentsHint => HasPayments
        ? string.Empty
        : "No place pays a prize yet - the places appear once the finishing order is known.";

    public bool ShowPaymentsHint => !HasPayments;

    /// <summary>"1st place (Ann Lee, $100) recorded as paid." - the line under the paid list.</summary>
    [ObservableProperty]
    private string _paymentStatus = string.Empty;

    /// <summary>The pending write for a Paid tick, so a test can wait for the save instead of racing it.</summary>
    public Task PaymentSave { get; private set; } = Task.CompletedTask;

    [ObservableProperty]
    private decimal _entryFee;

    [ObservableProperty]
    private decimal _hostFeePercentage;

    [ObservableProperty]
    private int _payoutPlaceCount;

    partial void OnEntryFeeChanged(decimal value) => RefreshPreview();

    partial void OnHostFeePercentageChanged(decimal value) => RefreshPreview();

    partial void OnPayoutPlaceCountChanged(int value)
    {
        // A negative count is not a field value to keep: it becomes "no places" and the box shows 0.
        if (value < 0)
        {
            PayoutPlaceCount = 0;
            return;
        }

        BuildPlaceRows();
        RefreshPreview();
    }

    /// <summary>Gross money the field is charged: the fee times everyone who plays.</summary>
    public decimal TotalEntryFees => EntryFee * EntrantCount;

    /// <summary>The share the host keeps, taken off the top before the places are paid.</summary>
    public decimal HostCut => TotalEntryFees * (HostFeePercentage / 100m);

    /// <summary>What is left for the places, in whole dollars - the same floor PrizePayoutService
    /// applies, so this preview matches the payout panel after the save.</summary>
    public decimal PrizePool => Math.Floor(Math.Max(0m, TotalEntryFees - HostCut));

    /// <summary>
    /// The prizes of every place not ticked as paid: the money the pay table still has to hand out.
    /// A tied place shares one label, so its rows are added up under that label.
    /// </summary>
    public decimal UnpaidPrizes => Payments.Where(p => !p.IsPaid).Sum(p => p.Amount);

    /// <summary>
    /// Entry fees still to collect against the fee typed now: each playing entrant's shortfall. An
    /// overpayment never cancels someone else's debt, the same rule as OutstandingEntryFees.
    /// </summary>
    public decimal UnpaidEntryFees => _tournament.Entrants
        .Where(e => !e.IsWaitlisted)
        .Sum(e => Math.Max(0m, EntryFee - e.EntryFeePaid));

    /// <summary>How many playing entrants are still short of the fee.</summary>
    public int UnpaidEntryFeeCount => _tournament.Entrants
        .Count(e => !e.IsWaitlisted && e.EntryFeePaid < EntryFee);

    /// <summary>Everything still to pay: the unpaid prizes plus the entry fees still to collect.</summary>
    public decimal StillToPayTotal => UnpaidPrizes + UnpaidEntryFees;

    public bool HasStillToPay => StillToPayTotal > 0m;

    /// <summary>
    /// True once any place holds a recorded hand-out, whether it was ticked here or earlier. A tick
    /// is written the moment it is made, so this window's Cancel cannot take it back - which is why
    /// the button says Close once it is true.
    /// </summary>
    public bool HasSavedTick => Payments.Any(p => p.HasRecord);

    /// <summary>
    /// "Cancel" while nothing has been saved, "Close" once a tick has: there is nothing left for
    /// Cancel to cancel, and a button that says it would be a small lie.
    /// </summary>
    public string CloseButtonLabel => HasSavedTick ? "Close" : "Cancel";

    /// <summary>
    /// "A tick is saved the moment you make it, so Close keeps it. Only the fee, the host cut and the
    /// places wait for Save money." - the line under the paid list that says what closing keeps.
    /// Empty until a tick has been made, which hides the line.
    /// </summary>
    public string TicksSavedNote => HasSavedTick
        ? "A tick is saved the moment you make it, so Close keeps it. Only the fee, the host cut and the places wait for Save money."
        : string.Empty;

    /// <summary>
    /// "Still to pay: 2nd place ($12) and 3rd place ($4) - $46 in all." - the one line the pay table
    /// needs at the end of the night. It names each unpaid place, then the entry fees still short,
    /// and reads the live fee, so typing a new one moves the figure at once. Empty while nothing is
    /// owed, which hides the line.
    /// </summary>
    public string StillToPayDisplay
    {
        get
        {
            var places = Payments
                .Where(p => !p.IsPaid)
                .GroupBy(p => p.PlaceDisplay)
                .Select(g => $"{g.First().PlaceLabel} ({g.Sum(p => p.Amount):C0})")
                .ToList();

            var parts = new List<string>();
            if (places.Count > 0)
            {
                // One "and" in the line: a comma list of places before the fees, or JoinAnd when the
                // places are the whole line.
                parts.Add(UnpaidEntryFees > 0m ? string.Join(", ", places) : JoinAnd(places));
            }

            if (UnpaidEntryFees > 0m)
            {
                parts.Add($"{UnpaidEntryFees:C0} in entry fees from {UnpaidEntryFeeCount} "
                    + (UnpaidEntryFeeCount == 1 ? "entrant" : "entrants"));
            }

            return parts.Count switch
            {
                0 => string.Empty,
                1 => $"Still to pay: {parts[0]}.",
                _ => $"Still to pay: {JoinAnd(parts)} - {StillToPayTotal:C0} in all."
            };
        }
    }

    /// <summary>"Entry fees $500 from 25 entrants · Host cut (10%) $50 · Prize pool $450".</summary>
    public string Summary =>
        $"Entry fees {TotalEntryFees:C0} from {EntrantCount} {(EntrantCount == 1 ? "entrant" : "entrants")}"
        + $"  ·  Host cut ({HostFeePercentage:0.##}%) {HostCut:C0}"
        + $"  ·  Prize pool {PrizePool:C0}";

    public decimal PercentageTotal => Places.Sum(p => p.Percentage);

    /// <summary>True when the places add up to 100% (or none are paid at all).</summary>
    public bool IsPercentageValid => PayoutPlaceCount == 0 || Math.Abs(PercentageTotal - 100m) < 0.01m;

    /// <summary>What is wrong with the typed money, or null when it can be saved.</summary>
    public string? Error
    {
        get
        {
            if (EntryFee < 0)
            {
                return "The entry fee can't be negative.";
            }

            if (HostFeePercentage < 0 || HostFeePercentage > 100)
            {
                return "The host fee must be between 0 and 100 percent.";
            }

            if (Places.Any(p => p.Percentage < 0))
            {
                return "A place's percentage can't be negative.";
            }

            if (!IsPercentageValid)
            {
                return $"The places must add up to 100% (they add up to {PercentageTotal:0.##}%).";
            }

            return null;
        }
    }

    public bool CanSave => Error is null;

    /// <summary>Gates the red line under the save button.</summary>
    public bool HasError => Error is not null;

    /// <summary>
    /// True when saving changes money that may already have moved: the event has finished (its places
    /// were decided, so its prizes may have been handed out) or entry fees have been taken.
    /// </summary>
    public bool HasWarning => WarningText.Length > 0;

    public string WarningText
    {
        get
        {
            var lines = new List<string>();

            var paid = Payments.Where(p => p.IsPaid).Select(p => p.PaidDisplay).ToList();
            if (paid.Count > 0)
            {
                lines.Add($"Recorded as paid: {JoinAnd(paid)}. "
                    + "Saving changes what a place is worth; money already handed out is not adjusted.");
            }

            // A tick that was taken back keeps its record, so the hand-out is named here too - the
            // director can see that money moved even though the place no longer counts as paid.
            var takenBack = Payments.Where(p => p.HasRecord && !p.IsPaid).Select(p => p.PaidDisplay).ToList();
            if (takenBack.Count > 0)
            {
                lines.Add($"Taken back: {JoinAnd(takenBack)}. The record is kept, so the hand-out is not lost.");
            }

            if (paid.Count == 0 && takenBack.Count == 0
                && _tournament.Status == TournamentStatus.Completed && PayoutPlaceCount > 0)
            {
                lines.Add($"This event has finished, so {PlaceNames()} may already have been paid out. "
                    + "Saving changes what each place is worth; money already handed out is not adjusted.");
            }

            var collected = PrizePayoutService.TotalEntryFeesCollected(_tournament);
            if (collected > 0)
            {
                lines.Add($"Entry fees already recorded as paid ({collected:C0}) stay on each entrant - "
                    + "the new fee changes only what is still to collect.");
            }

            return string.Join(" ", lines);
        }
    }

    /// <summary>The new rows to write, one per paid place - the caller tracks and saves them.</summary>
    public List<TournamentPrizePlace> BuildPrizePlaces() =>
        Places.Select(p => new TournamentPrizePlace
        {
            TournamentId = _tournament.Id,
            Place = p.Place,
            Percentage = p.Percentage
        }).ToList();

    /// <summary>"1st place", "1st and 2nd places", "1st, 2nd and 3rd places".</summary>
    private string PlaceNames()
    {
        var names = Places.Select(p => p.PlaceLabel).ToList();
        return names.Count switch
        {
            0 => "no places",
            1 => names[0],
            _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]
        };
    }

    /// <summary>
    /// Builds the "prizes paid" list from the places that pay money now. Only funded rows are listed:
    /// a place that pays nothing has no hand-out to record.
    /// </summary>
    private void BuildPaymentRows()
    {
        Payments.Clear();
        foreach (var row in PrizePayoutService.ComputePayouts(_tournament)
                     .Where(r => r.Payout > 0m)
                     .OrderBy(r => r.PlaceRangeStart)
                     .ThenBy(r => r.Entrant.DisplayName, StringComparer.OrdinalIgnoreCase))
        {
            var paymentRow = new PrizePaymentRowViewModel(row);
            paymentRow.PaidChanged += OnPaymentChanged;
            Payments.Add(paymentRow);
        }

        OnPropertyChanged(nameof(HasPayments));
        OnPropertyChanged(nameof(PaymentsHint));
        OnPropertyChanged(nameof(ShowPaymentsHint));
    }

    /// <summary>
    /// A Paid tick is written on the entrant straight away, so a recorded hand-out survives closing
    /// the window without a save - the same rule the roster's Paid box follows.
    /// </summary>
    private void OnPaymentChanged(object? sender, EventArgs e)
    {
        if (sender is PrizePaymentRowViewModel row)
        {
            PaymentStatus = row.IsPaid
                ? $"{row.PlaceLabel} ({row.EntrantName}, {row.Amount:C0}) recorded as paid."
                : row.HasRecord
                    ? $"{row.PlaceLabel} ({row.EntrantName}) marked as not paid. "
                        + $"The record of {row.Entrant.PrizePaid:C0} paid on {row.PaidOnDisplay} is kept."
                    : $"{row.PlaceLabel} ({row.EntrantName}) marked as not paid.";
            RefreshPreview();
            PaymentSave = PersistPaymentAsync();
        }
    }

    private async Task PersistPaymentAsync()
    {
        if (_savePayment is null)
        {
            return;
        }

        try
        {
            await _savePayment();
        }
        catch (Exception ex)
        {
            PaymentStatus = $"The payment was not saved: {ex.Message}";
        }
    }

    /// <summary>"a", "a and b", "a, b and c".</summary>
    private static string JoinAnd(List<string> parts) => parts.Count switch
    {
        1 => parts[0],
        2 => $"{parts[0]} and {parts[1]}",
        _ => string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1]
    };

    private void BuildPlaceRows()
    {
        var target = Math.Max(0, PayoutPlaceCount);
        while (Places.Count < target)
        {
            var row = new PrizePlaceInputViewModel(Places.Count + 1);
            row.PropertyChanged += OnPlaceChanged;
            Places.Add(row);
        }

        while (Places.Count > target)
        {
            var last = Places[^1];
            last.PropertyChanged -= OnPlaceChanged;
            Places.RemoveAt(Places.Count - 1);
        }
    }

    private void OnPlaceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PrizePlaceInputViewModel.Percentage))
        {
            RefreshPreview();
        }
    }

    /// <summary>Re-reads every derived line after a field changes (a test has no bindings to do it).</summary>
    private void RefreshPreview()
    {
        OnPropertyChanged(nameof(TotalEntryFees));
        OnPropertyChanged(nameof(HostCut));
        OnPropertyChanged(nameof(PrizePool));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(PercentageTotal));
        OnPropertyChanged(nameof(IsPercentageValid));
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(WarningText));
        OnPropertyChanged(nameof(HasWarning));
        OnPropertyChanged(nameof(UnpaidPrizes));
        OnPropertyChanged(nameof(UnpaidEntryFees));
        OnPropertyChanged(nameof(UnpaidEntryFeeCount));
        OnPropertyChanged(nameof(StillToPayTotal));
        OnPropertyChanged(nameof(HasStillToPay));
        OnPropertyChanged(nameof(StillToPayDisplay));
        OnPropertyChanged(nameof(HasSavedTick));
        OnPropertyChanged(nameof(CloseButtonLabel));
        OnPropertyChanged(nameof(TicksSavedNote));
    }

    /// <summary>
    /// Re-reads the paid rows after the saved money changed: a new fee or a new set of places changes
    /// what each place pays, so the list and the warning have to be built again from the new amounts.
    /// </summary>
    public void RefreshPayments()
    {
        BuildPaymentRows();
        RefreshPreview();
    }
}
