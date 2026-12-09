using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SquadSync.Domain;

namespace SquadSync.Infrastructure.Persistence.Configurations;

internal sealed class TeamRoleAssignmentConfiguration : IEntityTypeConfiguration<TeamRoleAssignment>
{
    public void Configure(EntityTypeBuilder<TeamRoleAssignment> builder)
    {
        builder.HasKey(assignment => assignment.Id);
        builder.Property(assignment => assignment.Id).ValueGeneratedNever();
        builder.Property(assignment => assignment.TeamRole).HasConversion<string>().IsRequired();
        builder.Property(assignment => assignment.AssignedAtUtc);
        builder.Property(assignment => assignment.EndedAtUtc);
        builder.ToTable(table => table.HasCheckConstraint("CK_TeamRoleAssignments_Period",
            "\"EndedAtUtc\" >= \"AssignedAtUtc\""));
        builder.HasOne<TeamMembership>().WithMany(membership => membership.RoleAssignments)
            .HasForeignKey(assignment => assignment.TeamMembershipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(assignment => assignment.TeamMembershipId);
        builder.HasIndex(assignment => new { assignment.TeamMembershipId, assignment.TeamRole })
            .IsUnique().HasFilter("\"EndedAtUtc\" IS NULL");
    }
}
