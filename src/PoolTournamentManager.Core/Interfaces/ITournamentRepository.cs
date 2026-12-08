using PoolTournamentManager.Core.Entities;

namespace PoolTournamentManager.Core.Interfaces;

public interface ITournamentRepository
{
    /// <summary>Every tournament, archived ones included - the Tournament tab's list is what hides
    /// archived rows (behind its Archived status filter), so restore never needs a second query.</summary>
    Task<List<Tournament>> GetAllAsync();
    Task<Tournament?> GetByIdAsync(Guid id);

    /// <summary>
    /// Every tournament with just the rows a player's career needs: its entrants (with their player
    /// or team) and its matches (with both sides' entrants and players). Read without change
    /// tracking, so asking for the season never disturbs the tournament open on the board. Archived
    /// events are included - they still happened.
    /// </summary>
    Task<List<Tournament>> GetHistoryAsync();

    /// <summary>
    /// Every tournament with the rows the data check reads - tables, matches, entrants and the
    /// bracket graph - read without change tracking, so a scan never disturbs the tournament open on
    /// the board. A repair loads the one tournament it is fixing again, tracked, in its own context.
    /// </summary>
    Task<List<Tournament>> GetIntegritySnapshotAsync();
    Task AddAsync(Tournament tournament);

    /// <summary>
    /// Archives a tournament (hides it from the working list) or restores it, by flipping
    /// <see cref="Tournament.IsArchived"/> and stamping/clearing <see cref="Tournament.ArchivedAtUtc"/>.
    /// Nothing else is touched: the bracket, matches, tables, entrants and results stay exactly as
    /// they were, so a mis-click can always be undone. No-op if the id doesn't exist.
    /// </summary>
    Task SetArchivedAsync(Guid tournamentId, bool archived);

    /// <summary>
    /// Permanently deletes a tournament and all of its owned data (entrants, tables, matches,
    /// bracket, prize places, ring/chip details). Players and Teams referenced by its entrants are
    /// NOT deleted. No-op if the id doesn't exist.
    /// </summary>
    Task DeleteAsync(Guid tournamentId);

    /// <summary>
    /// Explicitly marks an entity created by a Core service (and attached to an already-tracked
    /// aggregate's navigation collection) as newly-added, since change tracking can't infer that
    /// on its own for entities with client-generated keys reached only via graph fixup.
    /// </summary>
    void TrackNew(object entity);

    /// <summary>
    /// Explicitly marks an entity detached from an already-tracked aggregate's navigation
    /// collection/reference as removed, mirroring <see cref="TrackNew"/> for deletions - e.g.
    /// discarding a bracket/schedule so it can be regenerated with a newly-added entrant.
    /// </summary>
    void TrackRemoved(object entity);

    Task SaveChangesAsync();
}
