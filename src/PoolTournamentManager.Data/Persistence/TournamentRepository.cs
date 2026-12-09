using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Interfaces;

namespace PoolTournamentManager.Data.Persistence;

public class TournamentRepository : ITournamentRepository
{
    private readonly PoolTournamentDbContext _dbContext;

    public TournamentRepository(PoolTournamentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<Tournament>> GetAllAsync()
    {
        // Newest first, by real creation time. (Id is a random v4 GUID, so ordering by it produced
        // an arbitrary list order in which a newly created tournament landed anywhere.) The Id
        // tie-break only matters for rows that share a timestamp - e.g. tournaments that predate
        // CreatedAtUtc and were backfilled together by the AddTournamentCreatedAt migration - and
        // keeps that order deterministic between loads.
        return await _dbContext.Tournaments
            .OrderByDescending(t => t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .ToListAsync();
    }

    public async Task<Tournament?> GetByIdAsync(Guid id)
    {
        // AsSplitQuery(): these Includes fan out across six largely-unrelated sibling
        // collections (Entrants, Tables, Matches x3, Bracket.Nodes, RingGame.LedgerEntries,
        // ChipGame.Entries). A single-query LEFT JOIN across all of them multiplies row counts
        // together (entrants x matches x bracket nodes x ...), so a modest bracket returns many
        // thousands of duplicated rows to de-dupe client-side. Splitting into one SQL query per
        // collection avoids that blowup at the cost of extra round-trips, which is the right
        // trade-off for a local SQLite file.
        return await _dbContext.Tournaments
            .AsSplitQuery()
            .Include(t => t.Entrants).ThenInclude(e => e.Player)
            .Include(t => t.Tables)
            .Include(t => t.PrizePlaces)
            .Include(t => t.RoundSchedule)
            .Include(t => t.Matches).ThenInclude(m => m.Player1Entrant).ThenInclude(e => e!.Player)
            .Include(t => t.Matches).ThenInclude(m => m.Player2Entrant).ThenInclude(e => e!.Player)
            .Include(t => t.Matches).ThenInclude(m => m.Table)
            .Include(t => t.Bracket).ThenInclude(b => b!.Nodes).ThenInclude(n => n.Match)
            .Include(t => t.RingGame).ThenInclude(r => r!.LedgerEntries).ThenInclude(l => l.Entrant).ThenInclude(e => e!.Player)
            .Include(t => t.ChipGame).ThenInclude(c => c!.Entries)
            .Include(t => t.ChipGame).ThenInclude(c => c!.StartingRules)
            .FirstOrDefaultAsync(t => t.Id == id);
    }

    public async Task<List<Tournament>> GetHistoryAsync()
    {
        // AsNoTracking is deliberate. The app shares one tracked DbContext, and the tournament on
        // the board is already attached to it; a season read must not hand a second, editable copy
        // of every event back to the same context, nor mark anything as changed. Only the players
        // and matches are loaded - the bracket, tables, prizes and game details are not needed.
        return await _dbContext.Tournaments
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Entrants).ThenInclude(e => e.Player)
            .Include(t => t.Matches).ThenInclude(m => m.Player1Entrant).ThenInclude(e => e!.Player)
            .Include(t => t.Matches).ThenInclude(m => m.Player2Entrant).ThenInclude(e => e!.Player)
            .OrderBy(t => t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .ToListAsync();
    }

    public async Task<List<Tournament>> GetIntegritySnapshotAsync()
    {
        // AsNoTracking for the same reason the season read uses it: this scan loads every event's
        // graph, and the app shares one tracked DbContext with the tournament on the board. Only what
        // the checks read is loaded - no prizes, no ring/chip details, no round schedule.
        return await _dbContext.Tournaments
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Entrants).ThenInclude(e => e.Player)
            .Include(t => t.Tables)
            .Include(t => t.Matches)
            .Include(t => t.Bracket).ThenInclude(b => b!.Nodes).ThenInclude(n => n.Match)
            .OrderBy(t => t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .ToListAsync();
    }

    public async Task AddAsync(Tournament tournament)
    {
        _dbContext.Tournaments.Add(tournament);
        await _dbContext.SaveChangesAsync();
    }

    public async Task SetArchivedAsync(Guid tournamentId, bool archived)
    {
        // FindAsync (not GetByIdAsync) on purpose: archiving only changes two columns on the
        // tournament row, so there is no reason to load the bracket graph and every match with it.
        // The app's shared context already tracks the list rows, in which case this returns that
        // same instance and the caller's selection sees the new flag immediately.
        var tournament = await _dbContext.Tournaments.FindAsync(tournamentId);
        if (tournament is null)
        {
            return;
        }

        tournament.IsArchived = archived;
        tournament.ArchivedAtUtc = archived ? DateTime.UtcNow : null;
        await _dbContext.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid tournamentId)
    {
        // Load the whole owned graph first so every child (matches, bracket nodes, tables,
        // entrants, ring/chip detail rows) is tracked. EF then cascades the delete in the correct
        // dependency order - the tournament's internal foreign keys (Match -> Entrant/Table,
        // BracketNode -> Match) are Restrict, so a raw single DELETE relying on the database's own
        // cascade could hit those in the wrong order. Remove() + SaveChanges also detaches the
        // deleted entities from this (singleton) context's change tracker afterward.
        var tournament = await GetByIdAsync(tournamentId);
        if (tournament is null)
        {
            return;
        }

        _dbContext.Tournaments.Remove(tournament);
        await _dbContext.SaveChangesAsync();
    }

    public void TrackNew(object entity)
    {
        _dbContext.Add(entity);
    }

    public void TrackRemoved(object entity)
    {
        // Entry(...).State = Deleted marks only this entity, unlike Remove(), which walks the
        // whole reachable navigation graph and re-attaches everything on it (Match.Player1Entrant
        // .Player etc.) - GetByIdAsync's multiple Include paths onto the same entities (Matches
        // directly and via Bracket.Nodes.Match) mean that walk can visit an already-tracked entity
        // through two different paths and throw a duplicate-identity error.
        _dbContext.Entry(entity).State = EntityState.Deleted;
    }

    public async Task SaveChangesAsync()
    {
        await _dbContext.SaveChangesAsync();
    }
}
