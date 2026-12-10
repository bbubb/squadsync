using SquadSync.Domain;

namespace SquadSync.Application.Memberships;

public sealed record MembershipPerson(Guid Id, string FirstName, string LastName);

public sealed record MembershipRoleAssignment(Guid Id, TeamRole TeamRole);

public sealed record MembershipDetails(Guid Id, Guid TeamId, MembershipPerson Person,
    IReadOnlyList<MembershipRoleAssignment> RoleAssignments);
