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

    public TournamentMoneyViewModel(Tournament tournament)
    {
        _tournament = tournament;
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
    }

    /// <summary>The tournament being edited - the window's save writes onto this row.</summary>
    public Tournament Tournament => _tournament;

    public string TournamentName => _tournament.Name;

    /// <summary>How many entrants the fee is charged to. A waitlisted entrant doesn't play, so their
    /// fee is not in this event's pot (see PrizePayoutService).</summary>
    public int EntrantCount => _tournament.Entrants.Count(e => !e.IsWaitlisted);

    /// <summary>One "1st place: __ %" row per paid place, the same rows the settings form uses.</summary>
    public ObservableCollection<PrizePlaceInputViewModel> Places { get; } = new();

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

            if (_tournament.Status == TournamentStatus.Completed && PayoutPlaceCount > 0)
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
    }
}
