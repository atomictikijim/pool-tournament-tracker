using System.Collections.ObjectModel;
using System.Globalization;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>One line of the season standings list: place, player, won, lost and win rate.</summary>
public sealed class SeasonStandingRowViewModel
{
    public SeasonStandingRowViewModel(PlayerSeasonRecord record)
    {
        Place = record.Place.ToString(CultureInfo.CurrentCulture);
        Name = record.Name;
        Wins = record.MatchesWon.ToString(CultureInfo.CurrentCulture);
        Losses = record.MatchesLost.ToString(CultureInfo.CurrentCulture);
        WinPercentage = Percent(record.WinPercentage);
    }

    public string Place { get; }
    public string Name { get; }
    public string Wins { get; }
    public string Losses { get; }
    public string WinPercentage { get; }

    internal static string Percent(double ratio) =>
        Math.Round(ratio * 100d).ToString("0", CultureInfo.CurrentCulture) + "%";
}

/// <summary>One line of the head-to-head list: the opponent and how many matches each won.</summary>
public sealed class HeadToHeadRowViewModel
{
    public HeadToHeadRowViewModel(PlayerHeadToHead row)
    {
        Opponent = row.OpponentName;
        Wins = row.Wins.ToString(CultureInfo.CurrentCulture);
        Losses = row.Losses.ToString(CultureInfo.CurrentCulture);
    }

    public string Opponent { get; }
    public string Wins { get; }
    public string Losses { get; }
}

/// <summary>
/// The Players tab's drill-down for one selected player: their season record and place, their
/// attendance, the whole season standings and their head-to-head results. The numbers all come from
/// <see cref="PlayerHistoryService"/>, which reads the events the repository already has, so the
/// panel can't disagree with the standings rule.
/// </summary>
public sealed class PlayerHistoryViewModel
{
    private PlayerHistoryViewModel(
        string playerName,
        PlayerSeasonRecord? record,
        IReadOnlyList<PlayerHeadToHead> headToHead,
        IReadOnlyList<PlayerSeasonRecord> standings)
    {
        PlayerName = playerName;
        HasRecord = record is not null;

        Standings = new ObservableCollection<SeasonStandingRowViewModel>(
            standings.Select(row => new SeasonStandingRowViewModel(row)));
        HeadToHead = new ObservableCollection<HeadToHeadRowViewModel>(
            headToHead.Select(row => new HeadToHeadRowViewModel(row)));

        if (record is null)
        {
            Summary = "No completed matches yet.";
            Attendance = string.Empty;
            Standing = string.Empty;
            return;
        }

        Summary = $"{record.MatchesPlayed} matches: {record.MatchesWon} won, "
            + $"{record.MatchesLost} lost  ·  {SeasonStandingRowViewModel.Percent(record.WinPercentage)} won";
        Attendance = record.EventsEntered == 1
            ? $"Played in {record.EventsAttended} of 1 event entered"
            : $"Played in {record.EventsAttended} of {record.EventsEntered} events entered";
        Standing = $"{PlaceLabel(record.Place)} of {record.FieldSize} players by matches won";
    }

    public string PlayerName { get; }

    /// <summary>"12 matches: 8 won, 4 lost  ·  67% won", or a plain note that there are none yet.</summary>
    public string Summary { get; }

    /// <summary>"Played in 5 of 6 events entered" - empty when the player has no record yet.</summary>
    public string Attendance { get; }

    /// <summary>"3rd of 14 players by matches won" - empty when the player is not ranked yet.</summary>
    public string Standing { get; }

    public bool HasRecord { get; }

    public ObservableCollection<SeasonStandingRowViewModel> Standings { get; }

    public ObservableCollection<HeadToHeadRowViewModel> HeadToHead { get; }

    /// <summary>
    /// Builds the drill-down for one player from every tournament the repository returned. A player
    /// with no completed match is still shown, with a note instead of numbers.
    /// </summary>
    public static PlayerHistoryViewModel Build(Player player, IReadOnlyList<Tournament> tournaments)
    {
        var standings = PlayerHistoryService.BuildStandings(tournaments);
        var record = standings.FirstOrDefault(row => row.PlayerId == player.Id);
        var headToHead = record is null
            ? Array.Empty<PlayerHeadToHead>()
            : PlayerHistoryService.BuildHeadToHead(player.Id, tournaments);

        return new PlayerHistoryViewModel(player.FullName, record, headToHead, standings);
    }

    /// <summary>"1st", "2nd", "3rd", "11th" - the suffix a director would say out loud.</summary>
    private static string PlaceLabel(int place)
    {
        var suffix = place % 100 is >= 11 and <= 13
            ? "th"
            : (place % 10) switch
            {
                1 => "st",
                2 => "nd",
                3 => "rd",
                _ => "th"
            };

        return place.ToString(CultureInfo.CurrentCulture) + suffix;
    }
}
