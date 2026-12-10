namespace SquadSync.Domain;

public sealed class TeamRoleAssignment
{
    public TeamRoleAssignment(Guid id, Guid teamMembershipId, TeamRole teamRole, DateTimeOffset assignedAtUtc,
        DateTimeOffset? endedAtUtc = null)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Role assignment ID cannot be empty.", nameof(id));
        if (teamMembershipId == Guid.Empty)
            throw new ArgumentException("Team membership ID cannot be empty.", nameof(teamMembershipId));
        if (!Enum.IsDefined(teamRole))
            throw new ArgumentOutOfRangeException(nameof(teamRole), teamRole, "Team role must be a defined value.");

        Id = id;
        TeamMembershipId = teamMembershipId;
        TeamRole = teamRole;
        AssignedAtUtc = assignedAtUtc.ToUniversalTime();
        EndedAtUtc = endedAtUtc?.ToUniversalTime();
        if (EndedAtUtc < AssignedAtUtc)
            throw new ArgumentOutOfRangeException(nameof(endedAtUtc), "Role assignment cannot end before it starts.");
    }

    public Guid Id { get; }
    public Guid TeamMembershipId { get; }
    public TeamRole TeamRole { get; }
    public DateTimeOffset AssignedAtUtc { get; }
    public DateTimeOffset? EndedAtUtc { get; }
}
