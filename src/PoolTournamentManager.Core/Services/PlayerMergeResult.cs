namespace PoolTournamentManager.Core.Services;

/// <summary>
/// What a duplicate-player merge did: how many tournament entries moved to the kept row, which
/// tournaments already held both rows (so they were left alone), and whether the duplicate row was
/// removed. Two entries for one person in the same event would mean playing themselves, so such an
/// event keeps both rows until one of them is removed.
/// </summary>
public sealed record PlayerMergeResult(
    string KeptPlayerName,
    string RemovedPlayerName,
    int EntriesMoved,
    IReadOnlyList<string> TournamentsHoldingBoth,
    bool RemovedRowDeleted);
