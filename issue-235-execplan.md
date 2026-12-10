# Transition Team participation to retained periods and independent roles

This ExecPlan follows [PLANS.md](PLANS.md) for [Issue #235](https://github.com/bbubb/squadsync/issues/235).

## Purpose / Big Picture

Preserve Team membership, role, and roster history while letting a Person participate with several fixed roles or zero roles. Existing Members, Overview, Roster and Add Player workflows continue to work with the same routes. A current member counts once, and Add Player can roster a coach without removing the Coach assignment.

## Progress

- [x] 2026-12-09 Verify readiness, branch from `main` at `b92a98b`, and establish milestones.
- [x] 2026-12-09 Establish disposable PostgreSQL databases and verify the lifecycle model, fresh and upgrade migrations, and explicit seed.
- [x] 2026-12-09 Transition Application, persistence and existing HTTP endpoints, including PostgreSQL write coordination.
- [x] 2026-12-09 Refresh live Development OpenAPI, regenerate the client and verify the existing web screens and recovery tests.
- [x] 2026-12-09 Complete the browser/API/PostgreSQL smoke test and sync the current-state documentation.
- [x] 2026-12-09 Record final gate counts and prepare the draft review evidence.
- [x] Merge `origin/main` at `e95ed93` into the existing PR #251 branch.
- [x] Move the Add Player clock read after membership resolution and add ordering and concurrent creation regressions.
- [x] Rerun applicable gates and record evidence for the updated draft.

## Surprises & Discoveries

- Targeted escalations were required for Git refs and Docker Desktop on Windows. The PostgreSQL fixture ran in a named container bound to loopback on port `55435`, with temporary storage and separate fresh and upgrade databases.
- OpenAPI generation originally used Prettier defaults. The expanded role-array schema needed the repository's resolved Prettier settings so fresh generation and the format gate agree.
- The review regression reproduced the clock read while membership resolution was pending. A membership returned after that wait could have a join time later than the attempted Player assignment and roster entry.

## Decision Log

- Decision: Deliver one integration PR, with four validation milestones.
  Rationale: Lifetime uniqueness and the scalar role column are coupled to current reads and writes. The changed membership response is coupled to the generated web client. Independent deployments would require temporary dual contracts or dual writes with additional migration and concurrency risks.
  Date/Author: 2026-12-09 / Codex.
- Decision: Use a common PostgreSQL membership row lock for writes against an existing membership and recheck current eligibility after acquiring it. The partial Person–Team unique index arbitrates creation races.
  Rationale: Roles and roster entries are separate rows. Eligibility can change while a writer waits, so the eligibility check and write must share a transaction and membership lock.
  Date/Author: 2026-12-09 / Codex.
- Decision: Read the Add Player operation clock once after transactional membership resolution. Use that instant for each new participation record.
  Rationale: A request can wait for membership resolution while another transaction establishes participation. Roster input validation stays ahead of the transaction and uses the existing domain rules.
  Date/Author: 2026-12-10 UTC / Codex.

## Outcomes & Retrospective

The transition is implemented across the existing API routes and the web workspace. Browser validation used the loopback servers and disposable fixtures. Adding an existing coach reused the membership and displayed both assignments while increasing only the roster total. A committed Add Player POST with an intercepted response recovered through Refresh roster and updated both Members and Overview without a second POST.

The review amendment preserves these workflows and verifies that simultaneous creation requests for the same Person and Team leave one current membership, one Player assignment and one roster entry.

## Context and Orientation

[ADR 0003](docs/adr/0003-use-explicit-membership-model.md), the [domain lifecycle rules](docs/architecture/domain-model.md#roster-lifecycle--phase-4-direction), and the [Sprint 13 HTTP contract](docs/architecture/membership-roster-http-contract.md#sprint-13-participation-contract) govern the transition. Lifecycle mutation endpoints, management UI, match schema, authentication, dynamic roles and ownership transfer are outside #235. Existing Development-only route exposure and CORS stay within the accepted local boundary.

`apps/api/src/SquadSync.Domain` models membership and roster. Application owns the related use cases and ports. `apps/api/src/SquadSync.Infrastructure/Persistence` contains EF mappings, migrations, the demo seed and PostgreSQL adapters. Existing API controllers expose the membership and roster routes. `apps/web/src/features/teams` owns the workspace UI and query hooks. The committed OpenAPI snapshot and generated TypeScript schema are the client boundary.

## Plan of Work

1. Define UTC membership, role and roster periods and verify canonical roles and timestamps. Replace lifetime uniqueness with current-only indexes and restrictive foreign keys. Use one migration-time baseline for legacy rows, preserve existing Person, Team, membership, roster and profile IDs, and create one assignment per former scalar role. Update the explicit demo seed. Verify fresh and existing-schema migrations on separate disposable databases.
2. Accept the required `teamRoles` array, including empty, and project ordered current `roleAssignments` on membership reads. Filter current roster reads by entry, membership and Player assignment. Coordinate standalone roster creation and connected Add Player on the membership lock. Preserve atomic Person creation, unrelated assignments, route scoping, safe errors and retrievable 201 Locations. Verify rollback and races with real PostgreSQL.
3. Refresh OpenAPI from the Development API and regenerate web types. Update Members and Overview for current assignments and counts, and keep roster and Add Player flows working, including lost-response reconciliation. Cover multiple roles, zero roles and per-member counting in tests.
4. Run API/web gates and the browser/API/PostgreSQL smoke test. Update the canonical domain and HTTP sections and setup guidance to distinguish the delivered behavior, historical behavior and subsequent lifecycle endpoints. Check derivative summaries and prepare review evidence.

## Concrete Steps

- Start an isolated `postgres:18-alpine` fixture bound to a dedicated loopback port and use separate fresh and upgrade databases. Set `ConnectionStrings__SquadSync` explicitly for the selected fixture. Enable `SQUADSYNC_RUN_DATABASE_TESTS=1` only for database runs.
- From `apps/api`, run `dotnet restore`, `dotnet build` and `dotnet test`. Follow [API migration and seed setup](apps/api/README.md) for `dotnet ef database update`, `dotnet ef migrations has-pending-model-changes` and the explicit demo seed. Upgrade from the immediate predecessor after inserting known IDs and legacy role/roster values. Record test counts and fixture evidence.
- From `apps/web`, verify `node --version` and `pnpm --version`, run `pnpm install --frozen-lockfile`, then `pnpm api:refresh` against live Development Swagger and `pnpm api:generate`. Run `pnpm format:check`, `pnpm lint`, `pnpm api:check`, `pnpm typecheck`, `pnpm test` and `pnpm build`.
- Run the browser journey with loopback web/API and disposable fixture data. Verify Swagger, exact CORS behavior and non-Development 404 responses. Run `git diff --check` and review the generated snapshot and types together.

## Validation and Acceptance

- Fresh/upgrade migrations and repeated explicit seed succeed, model and snapshot agree, and existing records retain their IDs and receive the documented UTC baseline.
- PostgreSQL rejects duplicate current participation, role and roster rows and enforces restrictive references. Ended rows coexist with successor periods. Application verifies current roster eligibility within the write transaction.
- Connected Add Player creates or reuses current membership and Player assignment atomically, preserves other assignments and reports roster conflicts safely. Competing requests produce consistent results and failed writes roll back.
- Membership creates and reads handle roleless and multi-role participation. Lists and individual reads enforce Team scope and current status. Check safe 400/404/409 responses, exact 201/Location behavior, Development Swagger and CORS, and absent non-Development routes.
- Web renders one membership per Person with explicit zero-role display, shows current roster counts and reconciles a lost Add Player response without retrying the mutation. Check the real browser journey, generated types and all pinned web gates.
- Documentation matches the shipped API, migration and seed. Record any failed or unavailable evidence against its acceptance criterion.

## Idempotence and Recovery

Keep previously applied migrations immutable. Rerun migrations and seeds only on identified fixtures during validation. Treat a downgrade after assigning multiple roles or retaining history as potentially lossy and require the migration to reject a downgrade it cannot represent. Recreate the disposable fixture or restore its pre-upgrade snapshot for destructive recovery. Keep persistent local databases and volumes untouched. An unconfirmed mutation is reconciled through reads and scoped cache invalidation.

## Artifacts and Notes

- Branch `feature/235-participation-lifecycle`, baseline `b92a98b`.
- Migration `20261209175507_RetainTeamParticipation` applied on an empty database and after `20261009150000_RenameUserToPerson` on a separate database with legacy demo rows. `has-pending-model-changes` reported no differences. Seeded each database twice. On upgrade, the four original membership IDs mapped to Coach, Manager, Player and Player, original roster and profile IDs were preserved, and the membership, assignment and roster timestamps shared one migration baseline.
- API restore and build passed with zero build warnings or errors. The default run passed 536 tests and skipped 32 opt-in cases. With PostgreSQL enabled, all 573 tests passed with zero skips. Evidence includes current uniqueness and restrictive references, retained periods with current projections, real concurrent Add Player, and rollback of a staged assignment on a failed roster write.
- Frozen-lockfile install, format, lint, generated API comparison, typecheck, 109 web tests and the production build passed with Node `26.13.0` and pnpm `12.16.1`.
- Browser smoke exercised Development Swagger, retrievable Locations, the allowed loopback CORS origin and a denied origin, Production 404 for the management and Swagger routes, and independent totals for a second Team.
- Local Markdown path and heading links passed across the eight changed documents.
- Review amendment on `origin/main` at `e95ed93`: API restore and build passed. The default run passed 537 tests with 32 opt-in cases skipped. After applying the migrations to a fresh disposable PostgreSQL database, all 575 tests passed and EF reported no pending model changes. The new race case holds both transactions after they observe the missing membership and verifies one succeeds while the other hits the current-membership unique index.
- Review amendment web gates passed, including the pinned frozen install, format, lint, generated API comparison, typecheck, 109 tests and production build. The live Chrome smoke passed again, covering membership reuse, roleless display, counts, exact CORS, Production 404 and lost-response recovery.

## Interfaces and Dependencies

- .NET SDK, ASP.NET Core, EF Core/Npgsql, PostgreSQL 18, existing Application ports and an injectable UTC clock.
- Membership POST takes `personId` and `teamRoles`. Membership responses carry `roleAssignments` with `id` and `teamRole`; roster payloads and Add Player variants keep their existing shapes.
- `apps/web/openapi/squadsync.json`, `apps/web/src/lib/api/schema.d.ts`, existing TanStack Query hooks and feature components. No dependency version changes are expected.
