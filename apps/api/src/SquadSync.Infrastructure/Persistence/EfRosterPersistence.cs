using Microsoft.EntityFrameworkCore;
using Npgsql;
using SquadSync.Application.Rosters;
using SquadSync.Domain;

namespace SquadSync.Infrastructure.Persistence;

public sealed class EfRosterPersistence(SquadSyncDbContext dbContext) : IRosterPersistence, IRosterQueries
{
    public async Task<IReadOnlyList<RosterDetails>> GetByTeamIdAsync(Guid teamId, CancellationToken cancellationToken = default)
        => await CurrentRoster(teamId).ToListAsync(cancellationToken);

    public Task<RosterDetails?> GetByIdAsync(Guid teamId, Guid rosterEntryId, CancellationToken cancellationToken = default)
        => CurrentRoster(teamId, rosterEntryId).SingleOrDefaultAsync(cancellationToken);

    private IQueryable<RosterDetails> CurrentRoster(Guid teamId, Guid? rosterEntryId = null)
        => from entry in dbContext.RosterEntries.AsNoTracking()
            join membership in dbContext.TeamMemberships.AsNoTracking() on entry.TeamMembershipId equals membership.Id
            join person in dbContext.People.AsNoTracking() on membership.PersonId equals person.Id
            where membership.TeamId == teamId && membership.EndedAtUtc == null && entry.RemovedAtUtc == null &&
                (rosterEntryId == null || entry.Id == rosterEntryId) &&
                membership.RoleAssignments.Any(assignment => assignment.TeamRole == TeamRole.Player && assignment.EndedAtUtc == null)
            orderby person.LastName, person.FirstName, entry.Id
            select new RosterDetails(entry.Id, membership.Id,
                new RosterPerson(person.Id, person.FirstName, person.LastName), entry.JerseyNumber, entry.RosterStatus);

    public Task<TeamMembership?> GetMembershipAsync(Guid membershipId, CancellationToken cancellationToken = default)
        => dbContext.TeamMemberships.AsNoTracking()
            .Include(membership => membership.RoleAssignments.Where(assignment => assignment.EndedAtUtc == null))
            .SingleOrDefaultAsync(membership => membership.Id == membershipId && membership.EndedAtUtc == null, cancellationToken);

    public async Task AddEntryAsync(RosterEntry entry, CancellationToken cancellationToken = default)
    {
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken) : null;
        if (await ParticipationLock.ByIdAsync(dbContext, entry.TeamMembershipId, cancellationToken) is null)
            throw new RosterMembershipNotFoundException(entry.TeamMembershipId);
        if (!await dbContext.TeamRoleAssignments.AnyAsync(assignment => assignment.TeamMembershipId == entry.TeamMembershipId &&
            assignment.TeamRole == TeamRole.Player && assignment.EndedAtUtc == null, cancellationToken))
            throw new RosterMembershipNotPlayerException(entry.TeamMembershipId);

        dbContext.RosterEntries.Add(entry);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_RosterEntries_CurrentTeamMembershipId" or "PK_RosterEntries"
            })
        {
            throw new RosterEntryConflictException(entry.Id, entry.TeamMembershipId, exception);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation,
            ConstraintName: "FK_RosterEntries_TeamMemberships_TeamMembershipId"
        })
        {
            throw new RosterMembershipNotFoundException(entry.TeamMembershipId, exception);
        }
        finally
        {
            dbContext.Entry(entry).State = EntityState.Detached;
        }
    }
}
