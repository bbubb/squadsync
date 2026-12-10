using Microsoft.EntityFrameworkCore;
using SquadSync.Application.Rosters;
using SquadSync.Domain;

namespace SquadSync.Infrastructure.Persistence;

// Explicit bootstrap operation; never registered as a hosted service or invoked by ordinary startup.
public sealed class DevelopmentDemoSeeder(SquadSyncDbContext dbContext, IRosterPersistence rosterPersistence, TimeProvider clock)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        // Tests may supply an outer transaction and own its rollback. The command owns its transaction.
        await using var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var team = new Team(Id(1), "SquadSync Demo FC");
        await AddIfMissingAsync(team, team.Id, cancellationToken);
        var people = new[]
        {
            new Person(Id(11), "Casey Coach", "Demo"),
            new Person(Id(12), "Morgan Manager", "Demo"),
            new Person(Id(13), "Alex Player", "Demo"),
            new Person(Id(14), "Sam Player", "Demo")
        };
        var roles = new[] { TeamRole.Coach, TeamRole.Manager, TeamRole.Player, TeamRole.Player };
        var now = clock.GetUtcNow();
        for (var index = 0; index < people.Length; index++)
        {
            await AddIfMissingAsync(people[index], people[index].Id, cancellationToken);
            var membership = new TeamMembership(Id(21 + index), people[index].Id, team.Id, now);
            var existing = await dbContext.TeamMemberships.FindAsync([membership.Id], cancellationToken);
            if (existing is null)
            {
                membership.AssignRole(Id(51 + index), roles[index], now);
                dbContext.TeamMemberships.Add(membership);
            }
            else
            {
                RequireMatchingData(existing, membership, nameof(TeamMembership.JoinedAtUtc));
                var role = roles[index];
                if (!await dbContext.TeamRoleAssignments.AnyAsync(assignment => assignment.TeamMembershipId == membership.Id &&
                    assignment.TeamRole == role && assignment.EndedAtUtc == null, cancellationToken))
                    throw new InvalidOperationException("An existing demo membership is missing its original current role.");
            }
        }

        var profiles = new[]
        {
            new PlayerProfile(Id(31), people[2].Id, DominantFoot.Right, 70, 165m),
            new PlayerProfile(Id(32), people[3].Id, DominantFoot.Left, 68, 150m)
        };
        foreach (var profile in profiles)
        {
            await AddIfMissingAsync(profile, profile.Id, cancellationToken);
        }

        // Principals must exist in the database before Application loads the memberships.
        await dbContext.SaveChangesAsync(cancellationToken);
        var entries = new[]
        {
            new RosterEntry(Id(41), Id(23), "007", RosterStatus.Active, now),
            new RosterEntry(Id(42), Id(24), "12", RosterStatus.Reserved, now)
        };
        foreach (var entry in entries)
        {
            var existing = await dbContext.RosterEntries.FindAsync([entry.Id], cancellationToken);
            if (existing is null)
            {
                await rosterPersistence.AddEntryAsync(entry, cancellationToken);
            }
            else
            {
                RequireMatchingData(existing, entry, nameof(RosterEntry.AddedAtUtc));
            }
        }

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private async Task AddIfMissingAsync<TEntity>(TEntity expected, Guid id, CancellationToken cancellationToken)
        where TEntity : class
    {
        var existing = await dbContext.Set<TEntity>().FindAsync([id], cancellationToken);
        if (existing is null)
        {
            dbContext.Set<TEntity>().Add(expected);
        }
        else
        {
            RequireMatchingData(existing, expected);
        }
    }

    private void RequireMatchingData<TEntity>(TEntity existing, TEntity expected, string? startProperty = null)
        where TEntity : class
    {
        var actualValues = dbContext.Entry(existing).CurrentValues;
        var expectedValues = dbContext.Entry(expected).CurrentValues;
        if (actualValues.Properties.Any(property => property.Name != startProperty &&
            !Equals(actualValues[property], expectedValues[property])))
        {
            throw new InvalidOperationException(
                $"Demo seed identifier conflicts with existing {typeof(TEntity).Name} data. No existing rows will be changed.");
        }
    }

    private static Guid Id(int value) => Guid.Parse($"11100000-0000-0000-0000-{value:000000000000}");
}
