using SquadSync.Domain;

namespace SquadSync.Application.Rosters;

public interface IRosterPersistence
{
    Task<TeamMembership?> GetMembershipAsync(Guid membershipId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks current membership and Player eligibility and inserts within the same write transaction.
    /// Throws RosterEntryConflictException for a duplicate ID or current entry, RosterMembershipNotFoundException
    /// for a missing or ended membership, or RosterMembershipNotPlayerException for no current Player assignment.
    /// Other persistence failures propagate unchanged.
    /// </summary>
    Task AddEntryAsync(RosterEntry entry, CancellationToken cancellationToken = default);
}
