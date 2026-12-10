using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SquadSync.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RetainTeamParticipation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TeamMemberships_PersonId_TeamId",
                table: "TeamMemberships");

            migrationBuilder.DropIndex(
                name: "IX_RosterEntries_TeamMembershipId",
                table: "RosterEntries");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EndedAtUtc",
                table: "TeamMemberships",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "JoinedAtUtc",
                table: "TeamMemberships",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AddedAtUtc",
                table: "RosterEntries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RemovedAtUtc",
                table: "RosterEntries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TeamRoleAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamMembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    TeamRole = table.Column<string>(type: "text", nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamRoleAssignments", x => x.Id);
                    table.CheckConstraint("CK_TeamRoleAssignments_Period", "\"EndedAtUtc\" >= \"AssignedAtUtc\"");
                    table.ForeignKey(
                        name: "FK_TeamRoleAssignments_TeamMemberships_TeamMembershipId",
                        column: x => x.TeamMembershipId,
                        principalTable: "TeamMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // transaction_timestamp() is shared by every backfilled row in this migration.
            migrationBuilder.Sql("""
                UPDATE "TeamMemberships" SET "JoinedAtUtc" = transaction_timestamp();
                UPDATE "RosterEntries" SET "AddedAtUtc" = transaction_timestamp();
                INSERT INTO "TeamRoleAssignments" ("Id", "TeamMembershipId", "TeamRole", "AssignedAtUtc")
                SELECT gen_random_uuid(), "Id", "TeamRole", "JoinedAtUtc" FROM "TeamMemberships";
                """);

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "JoinedAtUtc", table: "TeamMemberships", type: "timestamp with time zone",
                nullable: false, oldClrType: typeof(DateTimeOffset), oldType: "timestamp with time zone", oldNullable: true);
            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "AddedAtUtc", table: "RosterEntries", type: "timestamp with time zone",
                nullable: false, oldClrType: typeof(DateTimeOffset), oldType: "timestamp with time zone", oldNullable: true);

            migrationBuilder.DropColumn(
                name: "TeamRole",
                table: "TeamMemberships");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_PersonId",
                table: "TeamMemberships",
                column: "PersonId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_PersonId_TeamId",
                table: "TeamMemberships",
                columns: new[] { "PersonId", "TeamId" },
                unique: true,
                filter: "\"EndedAtUtc\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TeamMemberships_Period",
                table: "TeamMemberships",
                sql: "\"EndedAtUtc\" >= \"JoinedAtUtc\"");

            migrationBuilder.CreateIndex(
                name: "IX_RosterEntries_CurrentTeamMembershipId",
                table: "RosterEntries",
                column: "TeamMembershipId",
                unique: true,
                filter: "\"RemovedAtUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RosterEntries_TeamMembershipId",
                table: "RosterEntries",
                column: "TeamMembershipId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RosterEntries_Period",
                table: "RosterEntries",
                sql: "\"RemovedAtUtc\" >= \"AddedAtUtc\"");

            migrationBuilder.CreateIndex(
                name: "IX_TeamRoleAssignments_TeamMembershipId",
                table: "TeamRoleAssignments",
                column: "TeamMembershipId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamRoleAssignments_TeamMembershipId_TeamRole",
                table: "TeamRoleAssignments",
                columns: new[] { "TeamMembershipId", "TeamRole" },
                unique: true,
                filter: "\"EndedAtUtc\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                LOCK TABLE "TeamMemberships", "TeamRoleAssignments", "RosterEntries" IN ACCESS EXCLUSIVE MODE;
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "TeamMemberships" WHERE "EndedAtUtc" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "TeamRoleAssignments" WHERE "EndedAtUtc" IS NOT NULL)
                        OR EXISTS (SELECT 1 FROM "RosterEntries" WHERE "RemovedAtUtc" IS NOT NULL)
                        OR EXISTS (
                            SELECT 1 FROM "TeamMemberships" m
                            WHERE (SELECT count(*) FROM "TeamRoleAssignments" a WHERE a."TeamMembershipId" = m."Id") <> 1
                        ) THEN
                        RAISE EXCEPTION 'Participation history or role cardinality cannot be represented by the previous schema.';
                    END IF;
                END $$;
                """);
            migrationBuilder.AddColumn<string>(
                name: "TeamRole", table: "TeamMemberships", type: "text", nullable: true);
            migrationBuilder.Sql("""
                UPDATE "TeamMemberships" m SET "TeamRole" = a."TeamRole"
                FROM "TeamRoleAssignments" a WHERE a."TeamMembershipId" = m."Id";
                """);
            migrationBuilder.AlterColumn<string>(
                name: "TeamRole", table: "TeamMemberships", type: "text", nullable: false,
                oldClrType: typeof(string), oldType: "text", oldNullable: true);
            migrationBuilder.DropTable(
                name: "TeamRoleAssignments");

            migrationBuilder.DropIndex(
                name: "IX_TeamMemberships_PersonId",
                table: "TeamMemberships");

            migrationBuilder.DropIndex(
                name: "IX_TeamMemberships_PersonId_TeamId",
                table: "TeamMemberships");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TeamMemberships_Period",
                table: "TeamMemberships");

            migrationBuilder.DropIndex(
                name: "IX_RosterEntries_CurrentTeamMembershipId",
                table: "RosterEntries");

            migrationBuilder.DropIndex(
                name: "IX_RosterEntries_TeamMembershipId",
                table: "RosterEntries");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RosterEntries_Period",
                table: "RosterEntries");

            migrationBuilder.DropColumn(
                name: "EndedAtUtc",
                table: "TeamMemberships");

            migrationBuilder.DropColumn(
                name: "JoinedAtUtc",
                table: "TeamMemberships");

            migrationBuilder.DropColumn(
                name: "AddedAtUtc",
                table: "RosterEntries");

            migrationBuilder.DropColumn(
                name: "RemovedAtUtc",
                table: "RosterEntries");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMemberships_PersonId_TeamId",
                table: "TeamMemberships",
                columns: new[] { "PersonId", "TeamId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RosterEntries_TeamMembershipId",
                table: "RosterEntries",
                column: "TeamMembershipId",
                unique: true);
        }
    }
}
