using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Interfaces;

public interface IPlayerRepository
{
    Task<List<Player>> GetAllAsync();
    Task<Player?> GetByIdAsync(Guid id);
    Task AddAsync(Player player);
    Task UpdateAsync(Player player);
    Task DeleteAsync(Player player);

    /// <summary>
    /// True if the player is entered in any tournament. Deleting such a player would violate the
    /// entrant foreign key (configured <c>DeleteBehavior.Restrict</c>), so callers block instead.
    /// </summary>
    Task<bool> IsReferencedAsync(Guid playerId);

    /// <summary>
    /// Merges the duplicate row into the kept one: every tournament entry moves to the kept player,
    /// blank profile fields are filled from the duplicate, and the duplicate row is deleted. Results
    /// are not touched - a match points at the entrant, and the entrant keeps its id.
    /// A tournament that already holds the kept player keeps its duplicate entry (two entries would
    /// be one person playing themselves) and is reported back; the duplicate row then stays.
    /// </summary>
    Task<PlayerMergeResult> MergeAsync(Guid keepPlayerId, Guid duplicatePlayerId);
}
