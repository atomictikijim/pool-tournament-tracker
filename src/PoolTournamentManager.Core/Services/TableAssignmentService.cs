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
}
