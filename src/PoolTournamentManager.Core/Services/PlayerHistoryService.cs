using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// One player's record across the events that have results: how many events they entered and
/// actually played in, their completed matches, and where that puts them in the season. Kept as
/// numbers rather than formatted text so the tab and any other reader share one rule.
/// </summary>
public sealed record PlayerSeasonRecord(
    Guid PlayerId,
    string Name,
    int EventsEntered,
    int EventsAttended,
    int MatchesWon,
    int MatchesLost,
    int Place,
    int FieldSize)
{
    public int MatchesPlayed => MatchesWon + MatchesLost;

    /// <summary>Won matches as a 0-1 share of the matches played. 0 when nothing has been played.</summary>
    public double WinPercentage => MatchesPlayed == 0 ? 0d : (double)MatchesWon / MatchesPlayed;
}

/// <summary>One opponent's record against a player: how many matches each of them won.</summary>
public sealed record PlayerHeadToHead(string OpponentName, int Wins, int Losses)
{
    public int Matches => Wins + Losses;
}

/// <summary>
/// The cross-tournament record of the players - the season standings, one player's attendance and
/// match record, and their head-to-head results against each opponent. The data is already there:
/// every <see cref="TournamentEntrant"/> ties a player to an event, and every <see cref="Match"/>
/// keeps both sides and the winner, so nothing new is stored.
///
/// A match counts once it is completed and actually has two sides. A bye never counts, because
/// nobody was beaten. A forfeit does count as the win or loss the bracket gave it - the result is
/// real even though no table was played - and a match still running is not a result yet.
///
/// An event counts as entered for every event the player is on the playing roster for. It counts
/// as attended only once the player has a match on a table there (running or finished), so a
/// withdrawal before play is an entry without an attendance. Archived events still count: they
/// happened, and archiving only hides them from the working list.
/// </summary>
public static class PlayerHistoryService
{
    /// <summary>
    /// The season standings: one row per player who has played at least one match, ordered by
    /// matches won, then win rate, then name. A player with no completed match yet is not ranked -
    /// there is nothing to rank them by - and does not appear.
    /// </summary>
    public static IReadOnlyList<PlayerSeasonRecord> BuildStandings(IEnumerable<Tournament> tournaments)
    {
        var tallies = Tallies(tournaments);

        var ranked = tallies.Values
            .Where(tally => tally.MatchesPlayed > 0)
            .OrderByDescending(tally => tally.Wins)
            .ThenByDescending(tally => tally.WinPercentage)
            .ThenBy(tally => tally.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return ranked
            .Select((tally, index) => new PlayerSeasonRecord(
                tally.PlayerId,
                tally.Name,
                tally.EventsEntered,
                tally.EventsAttended,
                tally.Wins,
                tally.Losses,
                index + 1,
                ranked.Count))
            .ToList();
    }

    /// <summary>
    /// How the player has done against each opponent across every event, ordered by the number of
    /// meetings and then by name. Empty for a player who has not played.
    /// </summary>
    public static IReadOnlyList<PlayerHeadToHead> BuildHeadToHead(
        Guid playerId,
        IEnumerable<Tournament> tournaments)
    {
        var opponents = new Dictionary<Guid, OpponentTally>();

        foreach (var tournament in tournaments)
        {
            var entrants = tournament.Entrants.ToDictionary(entrant => entrant.Id);
            var mine = tournament.Entrants
                .Where(entrant => entrant.PlayerId == playerId && !entrant.IsWaitlisted)
                .Select(entrant => entrant.Id)
                .ToHashSet();
            if (mine.Count == 0)
            {
                continue;
            }

            foreach (var match in tournament.Matches.Where(IsResult))
            {
                var (myEntrantId, opponentEntrantId) = Sides(match, mine);
                if (myEntrantId is null
                    || opponentEntrantId is null
                    || match.WinnerEntrantId is not { } winner
                    || (winner != myEntrantId && winner != opponentEntrantId)
                    || !entrants.TryGetValue(opponentEntrantId.Value, out var opponent))
                {
                    continue;
                }

                // A player and a team are both possible opponents; group each by its own identity so
                // the same team met in two events stays one line, and show the name it had then.
                var key = opponent.PlayerId ?? opponent.TeamId ?? opponent.Id;
                if (!opponents.TryGetValue(key, out var tally))
                {
                    tally = new OpponentTally { Name = opponent.Player?.FullName ?? opponent.DisplayName };
                    opponents.Add(key, tally);
                }

                if (winner == myEntrantId)
                {
                    tally.Wins++;
                }
                else
                {
                    tally.Losses++;
                }
            }
        }

        return opponents.Values
            .OrderByDescending(tally => tally.Matches)
            .ThenBy(tally => tally.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(tally => new PlayerHeadToHead(tally.Name, tally.Wins, tally.Losses))
            .ToList();
    }

    private static Dictionary<Guid, PlayerTally> Tallies(IEnumerable<Tournament> tournaments)
    {
        var tallies = new Dictionary<Guid, PlayerTally>();

        foreach (var tournament in tournaments)
        {
            var entrants = tournament.Entrants.ToDictionary(entrant => entrant.Id);
            var attendedEntrantIds = new HashSet<Guid>();
            foreach (var match in tournament.Matches.Where(match => !match.IsBye && IsResult(match)))
            {
                attendedEntrantIds.Add(match.Player1EntrantId);
                if (match.Player2EntrantId is { } second)
                {
                    attendedEntrantIds.Add(second);
                }
            }

            foreach (var entrant in tournament.Entrants)
            {
                if (entrant.IsWaitlisted || entrant.PlayerId is not { } playerId)
                {
                    continue;
                }

                var tally = Get(tallies, playerId, entrant.Player?.FullName ?? entrant.DisplayName);
                tally.EventsEntered++;
                if (attendedEntrantIds.Contains(entrant.Id))
                {
                    tally.EventsAttended++;
                }
            }

            foreach (var match in tournament.Matches.Where(IsResult))
            {
                if (match.WinnerEntrantId is not { } winner)
                {
                    continue;
                }

                var loserId = match.Player1EntrantId == winner
                    ? match.Player2EntrantId
                    : match.Player2EntrantId == winner
                        ? match.Player1EntrantId
                        : (Guid?)null;
                if (loserId is not { } loser
                    || !entrants.TryGetValue(winner, out var winningEntrant)
                    || !entrants.TryGetValue(loser, out var losingEntrant))
                {
                    continue;
                }

                if (winningEntrant.PlayerId is { } winnerId)
                {
                    Get(tallies, winnerId, winningEntrant.Player?.FullName ?? winningEntrant.DisplayName).Wins++;
                }

                if (losingEntrant.PlayerId is { } loserIdValue)
                {
                    Get(tallies, loserIdValue, losingEntrant.Player?.FullName ?? losingEntrant.DisplayName).Losses++;
                }
            }
        }

        return tallies;
    }

    /// <summary>A completed match with two sides. A bye never has a second side; a running match is
    /// not a result yet.</summary>
    private static bool IsResult(Match match) =>
        !match.IsBye && match.Status == MatchStatus.Completed;

    private static (Guid? Mine, Guid? Theirs) Sides(Match match, HashSet<Guid> mine)
    {
        if (mine.Contains(match.Player1EntrantId))
        {
            return (match.Player1EntrantId, match.Player2EntrantId);
        }

        if (match.Player2EntrantId is { } second && mine.Contains(second))
        {
            return (second, match.Player1EntrantId);
        }

        return (null, null);
    }

    private static PlayerTally Get(Dictionary<Guid, PlayerTally> tallies, Guid playerId, string name)
    {
        if (!tallies.TryGetValue(playerId, out var tally))
        {
            tally = new PlayerTally { PlayerId = playerId, Name = name };
            tallies.Add(playerId, tally);
        }

        return tally;
    }

    private sealed class PlayerTally
    {
        public Guid PlayerId { get; init; }
        public string Name { get; init; } = string.Empty;
        public int EventsEntered { get; set; }
        public int EventsAttended { get; set; }
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int MatchesPlayed => Wins + Losses;
        public double WinPercentage => MatchesPlayed == 0 ? 0d : (double)Wins / MatchesPlayed;
    }

    private sealed class OpponentTally
    {
        public string Name { get; init; } = string.Empty;
        public int Wins { get; set; }
        public int Losses { get; set; }
        public int Matches => Wins + Losses;
    }
}
