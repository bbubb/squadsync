using static SquadSync.IntegrationTests.ParticipationFixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SquadSync.Application.Rosters;
using SquadSync.Domain;
using SquadSync.Infrastructure.Persistence;
using Xunit;

namespace SquadSync.IntegrationTests;

[Collection("Transactional HTTP database")]
public class RosterPersistenceTests
{
    [DatabaseTheory]
    [Trait("Category", "Database")]
    [InlineData(PostgresErrorCodes.UniqueViolation, "IX_RosterEntries_CurrentTeamMembershipId", true)]
    [InlineData(PostgresErrorCodes.ForeignKeyViolation, "FK_RosterEntries_TeamMemberships_TeamMembershipId", false)]
    [InlineData(PostgresErrorCodes.UniqueViolation, "PK_RosterEntries", true)]
    public async Task KnownConstraintRaces_AreTranslatedAndFailedInsertDetached(string code, string constraint, bool conflict)
    {
        var failure = DatabaseFailure(code, constraint);
        var interceptor = new FailingSave(failure);
        await WithEligibleEntryAsync(interceptor, async (context, entry) =>
        {
            var actual = await Assert.ThrowsAnyAsync<Exception>(() => new EfRosterPersistence(context).AddEntryAsync(entry));
            if (conflict) Assert.IsType<RosterEntryConflictException>(actual);
            else Assert.IsType<RosterMembershipNotFoundException>(actual);
            Assert.Same(failure, actual.InnerException);
            Assert.Equal(EntityState.Detached, context.Entry(entry).State);
            Assert.DoesNotContain("private-provider-detail", actual.Message);
        });
    }

    [DatabaseTheory]
    [Trait("Category", "Database")]
    [InlineData(PostgresErrorCodes.UniqueViolation, "PK_Unrelated")]
    [InlineData(PostgresErrorCodes.UniqueViolation, "unrelated_index")]
    [InlineData(PostgresErrorCodes.ForeignKeyViolation, "unrelated_fk")]
    [InlineData(PostgresErrorCodes.CheckViolation, "IX_RosterEntries_CurrentTeamMembershipId")]
    public async Task UnrelatedDatabaseFailures_PropagateUnchanged(string code, string constraint)
    {
        var failure = DatabaseFailure(code, constraint);
        await WithEligibleEntryAsync(new FailingSave(failure), async (context, entry) =>
            Assert.Same(failure, await Assert.ThrowsAsync<DbUpdateException>(() =>
                new EfRosterPersistence(context).AddEntryAsync(entry))));
    }

    [DatabaseFact]
    [Trait("Category", "Database")]
    public async Task SaveCancellation_PropagatesWithOriginalToken()
    {
        using var source = new CancellationTokenSource();
        var failure = new OperationCanceledException(source.Token);
        var interceptor = new FailingSave(failure);
        await WithEligibleEntryAsync(interceptor, async (context, entry) =>
        {
            Assert.Same(failure, await Assert.ThrowsAsync<OperationCanceledException>(() =>
                new EfRosterPersistence(context).AddEntryAsync(entry, source.Token)));
            Assert.Equal(source.Token, interceptor.Token);
        });
    }

    [DatabaseFact]
    [Trait("Category", "Database")]
    public async Task IndividualProjection_IsTeamScopedAndPlayerOnly_WithoutLeavingRows()
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__SquadSync");
        Assert.False(string.IsNullOrWhiteSpace(connection), "Opt-in database tests require ConnectionStrings__SquadSync.");
        await using var context = new SquadSyncDbContext(new DbContextOptionsBuilder<SquadSyncDbContext>().UseNpgsql(connection).Options);
        var person = new Person(Guid.NewGuid(), "Alex", "Projection");
        var coach = new Person(Guid.NewGuid(), "Chris", "Coach");
        var team = new Team(Guid.NewGuid(), "Roster Projection Test");
        var playerMembership = MembershipWithRole(Guid.NewGuid(), person.Id, team.Id, TeamRole.Player);
        var coachMembership = MembershipWithRole(Guid.NewGuid(), coach.Id, team.Id, TeamRole.Coach);
        var entry = new RosterEntry(Guid.NewGuid(), playerMembership.Id, "007", RosterStatus.Suspended, DateTimeOffset.UnixEpoch);
        // Structural persistence permits this; reads must still filter non-Players.
        var invalidEntry = new RosterEntry(Guid.NewGuid(), coachMembership.Id, null, RosterStatus.Active, DateTimeOffset.UnixEpoch);
        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            context.People.AddRange(person, coach);
            context.Teams.Add(team);
            context.TeamMemberships.AddRange(playerMembership, coachMembership);
            context.RosterEntries.AddRange(entry, invalidEntry);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            var adapter = new EfRosterPersistence(context);
            Assert.Equal(new RosterDetails(entry.Id, playerMembership.Id,
                new RosterPerson(person.Id, "Alex", "Projection"), "007", RosterStatus.Suspended),
                await adapter.GetByIdAsync(team.Id, entry.Id));
            Assert.Null(await adapter.GetByIdAsync(Guid.NewGuid(), entry.Id));
            Assert.Null(await adapter.GetByIdAsync(team.Id, Guid.NewGuid()));
            Assert.Null(await adapter.GetByIdAsync(team.Id, invalidEntry.Id));
            Assert.Empty(context.ChangeTracker.Entries());
            await transaction.RollbackAsync();
        }
        context.ChangeTracker.Clear();
        Assert.False(await context.People.AnyAsync(p => p.Id == person.Id || p.Id == coach.Id));
        Assert.False(await context.Teams.AnyAsync(t => t.Id == team.Id));
        Assert.False(await context.TeamMemberships.AnyAsync(m => m.TeamId == team.Id));
        Assert.False(await context.RosterEntries.AnyAsync(e => e.Id == entry.Id || e.Id == invalidEntry.Id));
    }

    private static DbUpdateException DatabaseFailure(string code, string constraint)
        => new("private-provider-detail", new PostgresException("private-provider-detail", "ERROR", "ERROR", code, constraintName: constraint));

    private static Task WithEligibleEntryAsync(FailingSave interceptor, Func<SquadSyncDbContext, RosterEntry, Task> test)
        => new TransactionalHttpDatabase().RunAsync(async (_, context) =>
        {
            var person = new Person(Guid.NewGuid(), "Adapter", "Test");
            var team = new Team(Guid.NewGuid(), "Roster Adapter");
            var membership = MembershipWithRole(Guid.NewGuid(), person.Id, team.Id, TeamRole.Player);
            context.AddRange(person, team, membership);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            interceptor.Enabled = true;
            await test(context, new RosterEntry(Guid.NewGuid(), membership.Id, "007", RosterStatus.Active,
                DateTimeOffset.UnixEpoch));
        }, interceptor);

    // Inject the failure at SaveChanges after real PostgreSQL eligibility and locking.
    private sealed class FailingSave(Exception failure) : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }
        public CancellationToken Token { get; private set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Enabled) return ValueTask.FromResult(result);
            Token = cancellationToken;
            throw failure;
        }
    }
}
