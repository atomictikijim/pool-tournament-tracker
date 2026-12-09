using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Interfaces;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Data.Persistence;

public class PlayerRepository : IPlayerRepository
{
    private readonly PoolTournamentDbContext _dbContext;

    public PlayerRepository(PoolTournamentDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<List<Player>> GetAllAsync()
    {
        return await _dbContext.Players.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ToListAsync();
    }

    public async Task<Player?> GetByIdAsync(Guid id)
    {
        return await _dbContext.Players.FindAsync(id);
    }

    public async Task AddAsync(Player player)
    {
        _dbContext.Players.Add(player);
        await _dbContext.SaveChangesAsync();
    }

    public async Task UpdateAsync(Player player)
    {
        _dbContext.Players.Update(player);
        await _dbContext.SaveChangesAsync();
    }

    public async Task DeleteAsync(Player player)
    {
        _dbContext.Players.Remove(player);
        await _dbContext.SaveChangesAsync();
    }

    public async Task<bool> IsReferencedAsync(Guid playerId)
    {
        return await _dbContext.TournamentEntrants.AnyAsync(e => e.PlayerId == playerId);
    }

    public async Task<PlayerMergeResult> MergeAsync(Guid keepPlayerId, Guid duplicatePlayerId)
    {
        if (keepPlayerId == duplicatePlayerId)
        {
            throw new ArgumentException("Choose two different players to merge.");
        }

        var keep = await _dbContext.Players.FindAsync(keepPlayerId)
            ?? throw new InvalidOperationException("The player to keep no longer exists.");
        var duplicate = await _dbContext.Players.FindAsync(duplicatePlayerId)
            ?? throw new InvalidOperationException("The player to merge away no longer exists.");

        // Tracked rows, not a bulk update: the app shares one context with the tournament board, so
        // the entrant objects it is showing must change with the database. A match points at the
        // entrant, so moving the entrant keeps every result exactly where it was.
        var entries = await _dbContext.TournamentEntrants
            .Where(e => e.PlayerId == duplicatePlayerId)
            .ToListAsync();

        var tournamentIds = entries.Select(e => e.TournamentId).Distinct().ToList();
        var heldByBoth = (await _dbContext.TournamentEntrants
                .Where(e => e.PlayerId == keepPlayerId && tournamentIds.Contains(e.TournamentId))
                .Select(e => e.TournamentId)
                .ToListAsync())
            .ToHashSet();

        var moved = entries.Where(e => !heldByBoth.Contains(e.TournamentId)).ToList();
        foreach (var entry in moved)
        {
            entry.PlayerId = keepPlayerId;
            entry.Player = keep;
        }

        // A blank rating on the kept row is what splits the person's seeding; the duplicate's value
        // is better than nothing. A value the kept row already has always wins.
        keep.Email ??= string.IsNullOrWhiteSpace(duplicate.Email) ? null : duplicate.Email;
        keep.Phone ??= string.IsNullOrWhiteSpace(duplicate.Phone) ? null : duplicate.Phone;
        keep.FargoRate ??= duplicate.FargoRate;
        keep.TapRating ??= string.IsNullOrWhiteSpace(duplicate.TapRating) ? null : duplicate.TapRating;
        keep.ApaEightBallSkill ??= duplicate.ApaEightBallSkill;
        keep.ApaNineBallSkill ??= duplicate.ApaNineBallSkill;

        var blockedNames = await _dbContext.Tournaments
            .Where(t => heldByBoth.Contains(t.Id))
            .OrderBy(t => t.Name)
            .Select(t => t.Name)
            .ToListAsync();

        var deleted = moved.Count == entries.Count;
        if (deleted)
        {
            _dbContext.Players.Remove(duplicate);
        }

        await _dbContext.SaveChangesAsync();

        return new PlayerMergeResult(
            keep.FullName, duplicate.FullName, moved.Count, blockedNames, deleted);
    }
}
