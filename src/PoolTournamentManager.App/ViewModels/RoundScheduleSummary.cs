using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// One read-only row of the official round schedule on the Display window: a printed stage, the start
/// the APA publishes for it, and the sudden-death time that follows from the tournament's normal time
/// limit. The operators' Tournament tab edits the same values (see RoundScheduleRowViewModel).
/// </summary>
public sealed record RoundScheduleSummary(string Title, DateTime? StartsAtLocal, int? SuddenDeathMinutes)
{
    public string StartDisplay => StartsAtLocal?.ToString("M/d h:mm tt") ?? "Not scheduled";

    public string SuddenDeathDisplay =>
        RoundScheduleService.SuddenDeathAt(StartsAtLocal, SuddenDeathMinutes)?.ToString("M/d h:mm tt") ?? "—";
}
