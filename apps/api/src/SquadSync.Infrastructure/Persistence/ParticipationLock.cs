using Microsoft.EntityFrameworkCore;
using SquadSync.Domain;

namespace SquadSync.Infrastructure.Persistence;

internal static class ParticipationLock
{
    // Every writer that changes eligibility or roster participation must lock the same
    // membership row and check assignments in a separate statement after acquiring it.
    public static Task<TeamMembership?> ByPersonAsync(SquadSyncDbContext db, Guid teamId, Guid personId,
        CancellationToken cancellationToken)
        => FindAsync(db, $"""
            SELECT * FROM "TeamMemberships"
            WHERE "TeamId" = {teamId} AND "PersonId" = {personId} AND "EndedAtUtc" IS NULL
            FOR UPDATE
            """, cancellationToken);

    public static Task<TeamMembership?> ByIdAsync(SquadSyncDbContext db, Guid id, CancellationToken cancellationToken)
        => FindAsync(db, $"""
            SELECT * FROM "TeamMemberships" WHERE "Id" = {id} AND "EndedAtUtc" IS NULL FOR UPDATE
            """, cancellationToken);

    private static async Task<TeamMembership?> FindAsync(SquadSyncDbContext db, FormattableString sql,
        CancellationToken cancellationToken)
    {
        var memberships = await db.TeamMemberships.FromSqlInterpolated(sql).AsNoTracking().ToListAsync(cancellationToken);
        return memberships.SingleOrDefault();
    }
}
