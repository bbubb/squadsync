namespace SquadSync.Domain;

public sealed class TeamMembership
{
    private readonly List<TeamRoleAssignment> roleAssignments = [];

    public TeamMembership(Guid id, Guid personId, Guid teamId, DateTimeOffset joinedAtUtc,
        DateTimeOffset? endedAtUtc = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Membership ID cannot be empty.", nameof(id));
        }

        if (personId == Guid.Empty)
        {
            throw new ArgumentException("Person ID cannot be empty.", nameof(personId));
        }

        if (teamId == Guid.Empty)
        {
            throw new ArgumentException("Team ID cannot be empty.", nameof(teamId));
        }

        Id = id;
        PersonId = personId;
        TeamId = teamId;
        JoinedAtUtc = joinedAtUtc.ToUniversalTime();
        EndedAtUtc = endedAtUtc?.ToUniversalTime();
        if (EndedAtUtc < JoinedAtUtc)
            throw new ArgumentOutOfRangeException(nameof(endedAtUtc), "Membership cannot end before it starts.");
    }

    public Guid Id { get; }

    public Guid PersonId { get; }

    public Guid TeamId { get; }

    public DateTimeOffset JoinedAtUtc { get; }
    public DateTimeOffset? EndedAtUtc { get; }
    public IReadOnlyCollection<TeamRoleAssignment> RoleAssignments => roleAssignments.AsReadOnly();

    public TeamRoleAssignment AssignRole(Guid id, TeamRole teamRole, DateTimeOffset assignedAtUtc)
    {
        if (EndedAtUtc is not null)
            throw new InvalidOperationException("Roles can only be assigned to a current membership.");
        if (HasCurrentRole(teamRole))
            throw new InvalidOperationException("The membership already has this current role.");

        var assignment = new TeamRoleAssignment(id, Id, teamRole, assignedAtUtc);
        roleAssignments.Add(assignment);
        return assignment;
    }

    public bool HasCurrentRole(TeamRole teamRole) => roleAssignments.Any(assignment =>
        assignment.TeamRole == teamRole && assignment.EndedAtUtc is null);
}
