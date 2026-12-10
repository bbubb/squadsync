using SquadSync.Application.People;
using SquadSync.Application.Teams;
using SquadSync.Domain;

namespace SquadSync.Application.Memberships;

public sealed class CreateMembership(
    IMembershipPersistence memberships, ITeamPersistence teams, IPersonPersistence people, TimeProvider clock)
{
    public async Task<MembershipDetails> ExecuteAsync(
        Guid teamId, Guid personId, IReadOnlyList<TeamRole> teamRoles, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        TeamMembership membership;
        try
        {
            if (teamRoles is null || teamRoles.Any(role => !Enum.IsDefined(role)) ||
                teamRoles.Distinct().Count() != teamRoles.Count)
                throw new ArgumentException("Distinct, defined team roles are required.", nameof(teamRoles));
            var now = clock.GetUtcNow();
            membership = new TeamMembership(Guid.NewGuid(), personId, teamId, now);
            foreach (var role in teamRoles.Order())
                membership.AssignRole(Guid.NewGuid(), role, now);
        }
        catch (ArgumentException exception) when (exception.ParamName is "personId" or "teamId" or "teamRoles")
        {
            throw new MembershipValidationException(exception.ParamName, exception);
        }

        if (await teams.GetByIdAsync(teamId, cancellationToken) is null)
        {
            throw new MembershipReferenceNotFoundException();
        }
        var person = await people.GetByIdAsync(personId, cancellationToken)
            ?? throw new MembershipReferenceNotFoundException();

        var result = new MembershipDetails(membership.Id, membership.TeamId,
            new MembershipPerson(person.Id, person.FirstName, person.LastName),
            membership.RoleAssignments.Select(assignment => new MembershipRoleAssignment(assignment.Id, assignment.TeamRole)).ToArray());
        await memberships.AddAsync(membership, cancellationToken);
        return result;
    }
}
