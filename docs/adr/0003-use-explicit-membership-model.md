# ADR 0003: Use Team Membership as the Core Team-User Relationship

## Status

Accepted for Sprint 0 foundation.

Sprint 4 implementation clarification preserves the accepted membership relationship. The Sprint 13 amendment below revises its role cardinality and participation lifecycle upon owner approval and merge of the amendment PR; implementation follows through individually scoped issues.

Historical vocabulary: [ADR 0006](0006-represented-person-identity-api-contract.md) renames represented `User` to `Person` and `UserId` to `PersonId`; the relationship and role decision below remains unchanged.

## Context

SquadSync needs to represent how people participate in teams. A person may be a coach, player, manager, or viewer depending on the team context.

The MVP needs a model that is easy to understand, test, authorize, and represent in the frontend.

## Decision

SquadSync will model team participation through a `TeamMembership` relationship.

Core relationship:

```
User -> TeamMembership -> Team
TeamMembership -> one constrained TeamRole value
```

A user may have multiple memberships across teams. Each membership describes the user's relationship and has one constrained `TeamRole` value for the MVP. This does not require a persisted, dynamically configurable Role/Permission entity model.

### Sprint 4 Implementation Clarification

A represented `User` may have at most one membership per `Team`, and a `Team` may have many memberships. `TeamRole` is limited to `Owner`, `Coach`, `AssistantCoach`, `Manager`, `Player`, and `Viewer`. The exact fields, identifier invariants, and deferred concerns are defined in the [domain model's current membership contract](../architecture/domain-model.md#current-membership-implementation-contract).

Domain represents membership endpoints by identifiers and remains EF-independent. Following [ADR 0005](0005-ef-core-npgsql-persistence.md), Infrastructure owns foreign keys to `User` and `Team`, restrictive/no-cascade deletion for both relationships, uniqueness on `(UserId, TeamId)`, and readable string persistence for `TeamRole`. There is no separate `Role` table and no Phase 2 repository abstraction merely because membership exists.

## Sprint 13 amendment — participation and role assignments

[Planning tracker #208](https://github.com/bbubb/squadsync/issues/208) accepts separating Team participation from concurrent fixed role assignments (e.g. a player-coach). Upon approval and merge, this amendment supersedes the original single-role and lifetime uniqueness constraints; the remaining relationship, identifier and no-cascade decisions stand.

- One current TeamMembership per Person-Team pair. A membership has zero or more current TeamRoleAssignments, each carrying one existing constrained TeamRole; do not persist a configurable role-definition catalog.
- Membership, role assignments and roster participation each have UTC start/end timestamps. End rather than delete; rejoin, reassign or re-roster with new IDs. Preserve earlier records, Person and PlayerProfile. No general audit-history system.
- End role assignments individually; ending Player ends current roster participation, not other roles. End membership and its dependent current assignments/roster entry atomically. Roster-only removal preserves membership and assignments.
- Reject ordinary removal of a current Owner assignment or termination of its membership. Keep existing Development-only role recording; do not infer caller authority, require an Owner per Team or implement ownership transfer/recovery.
- Enforce current uniqueness in PostgreSQL; coordinate writes affecting membership/role/roster invariants transactionally. See the [Sprint 13 domain direction](../architecture/domain-model.md#roster-lifecycle--phase-4-direction) and [HTTP contract](../architecture/membership-roster-http-contract.md#sprint-13-participation-contract) for exact rules.

This amendment is soccer-specific and does not establish production authorization. The older implementation clarification is historical after the Sprint 13 transition.

## Consequences

### Benefits

- Easy to understand and explain.
- Fits the coach/team/roster workflow.
- Supports team-contextual authorization.
- Keeps frontend workflows straightforward.
- Allows one person to participate in different teams in different ways.

### Trade-offs

- Broader organization modeling is deferred.
- Future expansion may add additional relationships around clubs.
- Authorization should remain simple until product behavior requires more detail.

## Alternatives Considered

### Put Roles Directly on Users

Rejected. User-level roles do not represent team-specific context well. A user may be a coach on one team and a player or viewer on another.

### Use Only Player and Coach Tables Without Membership

Rejected. That would be simple initially but would make multi-team participation and authorization harder later.

## Review Trigger

Revisit this ADR if SquadSync needs to model clubs structures.
