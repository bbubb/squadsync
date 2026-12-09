using SquadSync.Application.Memberships;
using SquadSync.Domain;

namespace SquadSync.IntegrationTests;

internal static class ParticipationFixtures
{
    public static TeamMembership MembershipWithRole(Guid id, Guid personId, Guid teamId, TeamRole role)
    {
        var membership = new TeamMembership(id, personId, teamId, DateTimeOffset.UnixEpoch);
        membership.AssignRole(Guid.NewGuid(), role, membership.JoinedAtUtc);
        return membership;
    }

    public static IReadOnlyList<MembershipRoleAssignment> ReadRoles(TeamMembership membership)
        => membership.RoleAssignments.Select(role => new MembershipRoleAssignment(role.Id, role.TeamRole)).ToArray();
}
