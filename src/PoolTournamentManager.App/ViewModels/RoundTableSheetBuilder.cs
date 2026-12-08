using PoolTournamentManager.App.Services;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// Works out which round the sheet shows and what is on it. The round is the live one when the
/// format publishes a printed schedule (see RoundScheduleService.FindLiveRound), and otherwise the
/// round being played on the board - one with a match on a table, else the first with anything left
/// to play - so every format with rounds gets a sheet, not only the APA board that has a schedule.
/// </summary>
public static class RoundTableSheetBuilder
{
    public static RoundTableSheetViewModel? Build(
        Tournament? tournament, IReadOnlyList<RoundGroupViewModel> rounds, RoundStage? liveStage)
    {
        if (tournament is null)
        {
            return null;
        }

        if (FindRound(rounds, liveStage) is not { } round)
        {
            return null;
        }

        // Numbered over the whole round and only then filtered: a finished match leaves a gap in the
        // numbers rather than renumbering the boxes after it, which is how the printed sheet reads.
        var rows = new List<RoundTableRowViewModel>();
        for (var index = 0; index < round.Matches.Count; index++)
        {
            var row = round.Matches[index];
            if (row.Match is null || row.IsComplete)
            {
                continue;
            }

            rows.Add(new RoundTableRowViewModel(row, row.ApaMatchNumber ?? index + 1));
        }

        if (rows.Count == 0)
        {
            return null;
        }

        return new RoundTableSheetViewModel(round.Title, rows, BuildChips(tournament));
    }

    private static RoundGroupViewModel? FindRound(
        IReadOnlyList<RoundGroupViewModel> rounds, RoundStage? liveStage)
    {
        if (liveStage is not null
            && rounds.FirstOrDefault(r => r.RoundNumber == liveStage.RoundNumber && r.Side == liveStage.Side)
                is { } printed)
        {
            return printed;
        }

        // No printed stage (every format but Modified Single Elimination), or one the board no longer
        // has: follow the same priority as FindLiveRound - a round with a match on a table first, then
        // the first round with anything left to play.
        return rounds.FirstOrDefault(r => r.Matches.Any(m => m.IsInProgress))
            ?? rounds.FirstOrDefault(r => r.Matches.Any(m => m.Match is not null && !m.IsComplete));
    }

    /// <summary>Every table in label order, described by whatever unfinished match holds it.</summary>
    internal static IReadOnlyList<RoundTableChipViewModel> BuildChips(Tournament tournament) =>
        tournament.Tables
            .OrderBy(TournamentStateService.TableLabelNumber)
            .ThenBy(t => t.Label, StringComparer.OrdinalIgnoreCase)
            .Select(table =>
            {
                if (TableAssignmentService.FindHolder(tournament, table.Id) is not { } holder)
                {
                    return new RoundTableChipViewModel(table.Label, "free", isLive: false, isPicked: false);
                }

                var players = DescribePlayers(tournament, holder);
                return holder.Status == MatchStatus.InProgress
                    ? new RoundTableChipViewModel(table.Label, $"{players}  ·  live", isLive: true, isPicked: false)
                    : new RoundTableChipViewModel(table.Label, $"{players}  ·  picked", isLive: false, isPicked: true);
            })
            .ToList();

    internal static string Summarize(
        IReadOnlyList<RoundTableRowViewModel> rows, IReadOnlyList<RoundTableChipViewModel> tables)
    {
        var toPlay = rows.Count(r => r.IsStartable);
        var playing = rows.Count(r => r.IsInProgress);
        var free = tables.Count(t => !t.IsLive && !t.IsPicked);

        var parts = new List<string>();
        if (toPlay > 0)
        {
            parts.Add(toPlay == 1 ? "1 to play" : $"{toPlay} to play");
        }

        if (playing > 0)
        {
            parts.Add(playing == 1 ? "1 on a table" : $"{playing} on tables");
        }

        parts.Add(free == 1 ? "1 table free" : $"{free} tables free");
        return string.Join("  ·  ", parts);
    }

    private static string DescribePlayers(Tournament tournament, Match match)
    {
        string Name(Guid? entrantId) => entrantId is { } id
            ? tournament.Entrants.FirstOrDefault(e => e.Id == id)?.DisplayName ?? "TBD"
            : "BYE";

        return $"{Name(match.Player1EntrantId)} vs {Name(match.Player2EntrantId)}";
    }
}
