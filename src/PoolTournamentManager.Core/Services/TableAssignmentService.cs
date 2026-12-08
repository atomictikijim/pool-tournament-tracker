using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// Who is holding a table. A table is held by any match still to be played or being played - a
/// Scheduled match with a table picked for it before its round started, or an InProgress match on
/// it. A finished match keeps its table as history but no longer holds it, so the table is free for
/// the next match.
///
/// This is deliberately the one rule behind the picker's list, Start and Reopen. They used to
/// disagree - the picker saw a pre-round pick, Start only saw a match already in progress - which is
/// how two boxes could be given the same table.
/// </summary>
public static class TableAssignmentService
{
    /// <summary>True while <paramref name="match"/> still holds the table it is assigned to.</summary>
    public static bool HoldsTable(Match match) =>
        match.TableId is not null
        && match.Status is MatchStatus.Scheduled or MatchStatus.InProgress;

    /// <summary>
    /// The unfinished match holding <paramref name="tableId"/>, ignoring
    /// <paramref name="exceptMatchId"/> (the box asking), or null when the table is free.
    /// </summary>
    public static Match? FindHolder(Tournament tournament, Guid tableId, Guid? exceptMatchId = null) =>
        tournament.Matches.FirstOrDefault(m =>
            (exceptMatchId is null || m.Id != exceptMatchId.Value)
            && m.TableId == tableId
            && HoldsTable(m));

    /// <summary>
    /// Plans the tables for a round's matches in one action: each match still to start and without
    /// a table of its own takes the next free table, in match order. Only free tables are used (the
    /// same rule the pickers list from), a match that already has a pick keeps it, and once the free
    /// tables run out the remaining matches simply wait rather than being given one someone holds.
    /// Pure: it returns the pairs to apply and changes nothing itself.
    /// </summary>
    public static IReadOnlyList<TableAssignment> PlanAssignments(
        Tournament tournament,
        IEnumerable<Match> matchesInOrder,
        IReadOnlyList<Table> tablesInOrder)
    {
        var free = tablesInOrder.Where(table => FindHolder(tournament, table.Id) is null).ToList();
        var nextFree = 0;
        var plan = new List<TableAssignment>();

        foreach (var match in matchesInOrder)
        {
            if (nextFree == free.Count)
            {
                break;
            }

            // A match already on a table (in play, or picked before its round started) keeps it -
            // assigning a round must not shuffle picks the director already made. A match with no
            // opponent yet (IsBye) can't be played, so it is left waiting too.
            if (match.Status != MatchStatus.Scheduled || match.TableId is not null || match.IsBye)
            {
                continue;
            }

            plan.Add(new TableAssignment(match, free[nextFree++]));
        }

        return plan;
    }
}

/// <summary>One planned pick: the match and the free table it should take.</summary>
public readonly record struct TableAssignment(Match Match, Table Table);
