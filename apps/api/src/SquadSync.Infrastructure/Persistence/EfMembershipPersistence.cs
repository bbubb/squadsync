using Microsoft.EntityFrameworkCore;
using Npgsql;
using SquadSync.Application.Memberships;
using SquadSync.Domain;

namespace SquadSync.Infrastructure.Persistence;

public sealed class EfMembershipPersistence(SquadSyncDbContext dbContext) : IMembershipPersistence
{
    public Task<MembershipDetails?> GetByIdAsync(
        Guid teamId, Guid membershipId, CancellationToken cancellationToken = default)
        => CurrentMemberships(teamId, membershipId).SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<MembershipDetails>> GetByTeamIdAsync(
        Guid teamId, CancellationToken cancellationToken = default)
        => await CurrentMemberships(teamId).ToListAsync(cancellationToken);

    private IQueryable<MembershipDetails> CurrentMemberships(Guid teamId, Guid? membershipId = null)
        => from membership in dbContext.TeamMemberships.AsNoTracking()
           join person in dbContext.People.AsNoTracking() on membership.PersonId equals person.Id
           where membership.TeamId == teamId && membership.EndedAtUtc == null &&
               (membershipId == null || membership.Id == membershipId)
           orderby person.LastName, person.FirstName, membership.Id
           select new MembershipDetails(membership.Id, membership.TeamId,
               new MembershipPerson(person.Id, person.FirstName, person.LastName),
               membership.RoleAssignments.Where(assignment => assignment.EndedAtUtc == null)
                   .Select(assignment => new MembershipRoleAssignment(assignment.Id, assignment.TeamRole)).ToList());

    public async Task AddAsync(TeamMembership membership, CancellationToken cancellationToken = default)
    {
        dbContext.TeamMemberships.Add(membership);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_TeamMemberships_PersonId_TeamId"
        })
        {
            throw new MembershipConflictException(exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation,
            ConstraintName: "FK_TeamMemberships_People_PersonId" or "FK_TeamMemberships_Teams_TeamId"
        })
        {
            throw new MembershipReferenceNotFoundException(exception);
        }
        finally
        {
            foreach (var assignment in membership.RoleAssignments.ToArray())
                dbContext.Entry(assignment).State = EntityState.Detached;
            dbContext.Entry(membership).State = EntityState.Detached;
        }
    }
}
