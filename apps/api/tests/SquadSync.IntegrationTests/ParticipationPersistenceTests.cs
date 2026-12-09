using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using SquadSync.Api.Memberships;
using SquadSync.Application.Rosters;
using SquadSync.Domain;
using SquadSync.Infrastructure.Persistence;
using Xunit;

namespace SquadSync.IntegrationTests;

[Collection("Transactional HTTP database")]
public sealed class ParticipationPersistenceTests
{
    [DatabaseFact]
    [Trait("Category", "Database")]
    public async Task ConcurrentAddPlayer_UsesOneMembershipAndKeepsOnePlayerAssignmentAndEntry()
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__SquadSync");
        Assert.False(string.IsNullOrWhiteSpace(connection));
        var schema = "participation_race_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SquadSyncDbContext>().UseNpgsql(
            new NpgsqlConnectionStringBuilder(connection) { SearchPath = schema, Pooling = false }.ConnectionString).Options;
        await using var setup = new SquadSyncDbContext(options);
        // Interpolated schema names contain only a fixed prefix and a hexadecimal GUID.
#pragma warning disable EF1002
        await setup.Database.ExecuteSqlRawAsync($"CREATE SCHEMA {schema}");
        try
        {
            await setup.Database.ExecuteSqlRawAsync(setup.GetService<IMigrator>().GenerateScript());
            var team = new Team(Guid.NewGuid(), "Concurrent Add Player");
            var person = new Person(Guid.NewGuid(), "Racing", "Coach");
            var membership = new TeamMembership(Guid.NewGuid(), person.Id, team.Id, DateTimeOffset.UnixEpoch);
            var coach = membership.AssignRole(Guid.NewGuid(), TeamRole.Coach, membership.JoinedAtUtc);
            setup.AddRange(team, person, membership);
            await setup.SaveChangesAsync();
            setup.ChangeTracker.Clear();

            var results = await Task.WhenAll(AddAsync(), AddAsync());
            Assert.IsType<AddPlayerConflictException>(Assert.Single(results, result => result is not null));
            Assert.Equal(membership.Id, (await setup.TeamMemberships.SingleAsync()).Id);
            Assert.Equal(membership.Id, (await setup.RosterEntries.SingleAsync()).TeamMembershipId);
            var roles = await setup.TeamRoleAssignments.ToArrayAsync();
            Assert.Equal(coach.Id, Assert.Single(roles, role => role.TeamRole == TeamRole.Coach).Id);
            Assert.Single(roles, role => role.TeamRole == TeamRole.Player);

            async Task<Exception?> AddAsync()
            {
                await using var db = new SquadSyncDbContext(options);
                return await Record.ExceptionAsync(() => new AddPlayer(new EfAddPlayerPersistence(db), TimeProvider.System)
                    .ExecuteAsync(team.Id, person.Id, null, "007", RosterStatus.Active));
            }
        }
        finally
        {
            await setup.Database.ExecuteSqlRawAsync($"DROP SCHEMA {schema} CASCADE");
        }
#pragma warning restore EF1002
    }

    [DatabaseFact]
    [Trait("Category", "Database")]
    public async Task CurrentPeriods_KeepHistoryScopeReadsAndEnforceConstraints()
    {
        await new TransactionalHttpDatabase().RunAsync(async (client, db) =>
        {
            var start = DateTimeOffset.UnixEpoch;
            var end = start.AddDays(1);
            var team = new Team(Guid.NewGuid(), "Participation periods");
            var person = new Person(Guid.NewGuid(), "Returning", "Player");
            var roleless = new Person(Guid.NewGuid(), "Unassigned", "Member");
            var previous = new TeamMembership(Guid.NewGuid(), person.Id, team.Id, start, end);
            var returned = new TeamMembership(Guid.NewGuid(), person.Id, team.Id, end);
            var pastRole = new TeamRoleAssignment(Guid.NewGuid(), returned.Id, TeamRole.Player, end, end);
            var player = returned.AssignRole(Guid.NewGuid(), TeamRole.Player, end);
            var coach = returned.AssignRole(Guid.NewGuid(), TeamRole.Coach, end);
            var priorRoster = new RosterEntry(Guid.NewGuid(), previous.Id, "9", RosterStatus.Active, start, end);
            var removedRoster = new RosterEntry(Guid.NewGuid(), returned.Id, "10", RosterStatus.Active, end, end);
            db.AddRange(team, person, roleless, previous, returned, pastRole, priorRoster, removedRoster);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var membershipPath = $"/api/teams/{team.Id}/memberships";
            var rosterPath = $"/api/teams/{team.Id}/roster";
            var rolelessResponse = await client.PostAsJsonAsync(membershipPath, new { personId = roleless.Id, teamRoles = Array.Empty<string>() });
            Assert.Equal(HttpStatusCode.Created, rolelessResponse.StatusCode);
            var withoutRoles = (await rolelessResponse.Content.ReadFromJsonAsync<MembershipResponse>())!;
            Assert.Empty(withoutRoles.RoleAssignments);
            Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(rosterPath,
                new { teamMembershipId = withoutRoles.Id, rosterStatus = "Active" })).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{membershipPath}/{previous.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{rosterPath}/{removedRoster.Id}")).StatusCode);

            var current = (await client.GetFromJsonAsync<MembershipResponse[]>(membershipPath))!;
            Assert.Equal(2, current.Length);
            Assert.Equal(new[] { coach.Id, player.Id }, current.Single(member => member.Id == returned.Id)
                .RoleAssignments.Select(assignment => assignment.Id));
            var rostered = await client.PostAsJsonAsync(rosterPath,
                new { teamMembershipId = returned.Id, rosterStatus = "Suspended" });
            Assert.Equal(HttpStatusCode.Created, rostered.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(rostered.Headers.Location)).StatusCode);

            await RejectAsync(db, new TeamMembership(Guid.NewGuid(), person.Id, team.Id, end),
                PostgresErrorCodes.UniqueViolation, "IX_TeamMemberships_PersonId_TeamId");
            await RejectAsync(db, new TeamRoleAssignment(Guid.NewGuid(), returned.Id, TeamRole.Player, end),
                PostgresErrorCodes.UniqueViolation, "IX_TeamRoleAssignments_TeamMembershipId_TeamRole");
            await RejectAsync(db, new RosterEntry(Guid.NewGuid(), returned.Id, null, RosterStatus.Active, end),
                PostgresErrorCodes.UniqueViolation, "IX_RosterEntries_CurrentTeamMembershipId");
            await RejectAsync(db, new TeamRoleAssignment(Guid.NewGuid(), Guid.NewGuid(), TeamRole.Player, end),
                PostgresErrorCodes.ForeignKeyViolation, "FK_TeamRoleAssignments_TeamMemberships_TeamMembershipId");
            var transaction = db.Database.CurrentTransaction!;
            await transaction.CreateSavepointAsync("before_delete");
            var restricted = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                $"""DELETE FROM "TeamMemberships" WHERE "Id" = {returned.Id}"""));
            Assert.Equal(PostgresErrorCodes.RestrictViolation, restricted.SqlState);
            await transaction.RollbackToSavepointAsync("before_delete");
        });
    }

    private static async Task RejectAsync(SquadSyncDbContext db, object entity, string sqlState, string constraint)
    {
        db.Add(entity);
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var postgres = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(sqlState, postgres.SqlState);
        Assert.Equal(constraint, postgres.ConstraintName);
        db.ChangeTracker.Clear();
    }
}
