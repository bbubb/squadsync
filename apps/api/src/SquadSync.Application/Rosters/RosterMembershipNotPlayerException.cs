namespace SquadSync.Application.Rosters;

public sealed class RosterMembershipNotPlayerException(Guid membershipId)
    : InvalidOperationException($"Team membership '{membershipId}' requires a current Player assignment to join the roster.")
{
    public Guid TeamMembershipId { get; } = membershipId;
}
