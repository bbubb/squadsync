# SquadSync API

The initial SquadSync API foundation is an ASP.NET Core modular-monolith solution at `apps/api/SquadSync.sln`. It contains API, Application, Domain, Infrastructure, unit-test, and integration-test projects.

## Prerequisite

Install the stable [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The repository-root [`global.json`](../../global.json) requires SDK `10.0.100` or a newer stable **10.0** feature band/patch (`latestFeature`); it does not permit .NET 8, .NET 9, or .NET 11 to substitute for .NET 10. The SDK requirement is independent of the projects' `net10.0` target framework. From this repository, verify your selected and installed SDKs:

```bash
dotnet --version
dotnet --list-sdks
```

If SDK selection fails, install a stable .NET 10 SDK, then rerun these commands. A newer 10.0 SDK (for example, `10.0.4xx`) is compatible; an exact `10.0.100` patch installation is **not** required.

## Local setup and validation

From the repository root, run:

```bash
cd apps/api
dotnet restore
dotnet build
dotnet test
```

`dotnet test` runs both the unit-test and in-process HTTP integration-test projects. Database tests are skipped unless `SQUADSYNC_RUN_DATABASE_TESTS=1`, so ordinary validation requires no database, Docker service, environment variables, secrets, or connection strings.

The in-process HTTP tests verify liveness, unavailable-database readiness, Development-only controller mapping, built-in request validation, and safe errors using a test server. People and Team endpoint tests exercise the real controllers and Application use cases with controlled persistence adapters registered only in the test host. The shared HTTP factory fixes database and demo-seed configuration before service registration, so machine-level connection strings do not affect these tests. Probe controllers live only in the test assembly and are explicitly registered by probe tests; they never ship in the API. These tests do not require a running PostgreSQL instance. The separate manual local smoke check below verifies connectivity to the Compose database.

## Local PostgreSQL smoke check

Start PostgreSQL using [`infra/docker/README.md`](../../infra/docker/README.md). With the example `.env` values, configure the API connection string as follows.

In PowerShell, from `apps/api`:

```powershell
$env:ConnectionStrings__SquadSync = "Host=127.0.0.1;Port=5432;Database=squadsync;Username=squadsync;Password=local_dev_password"
```

In a POSIX-compatible shell:

```bash
export ConnectionStrings__SquadSync='Host=127.0.0.1;Port=5432;Database=squadsync;Username=squadsync;Password=local_dev_password'
```

These are example local credentials from `.env.example`, not production credentials. If you changed the local database settings, use the same values here. ASP.NET Core maps the double underscore to the `ConnectionStrings:SquadSync` configuration key.

## EF migrations and database validation

From `apps/api`, restore the repository-local EF CLI tool (pinned to `10.0.0`):

```powershell
dotnet tool restore
dotnet ef --version
```

Start PostgreSQL using the existing [Compose workflow](../../infra/docker/README.md) and confirm `docker compose ps` reports healthy. Set `ConnectionStrings__SquadSync` to the local connection string matching the ignored `infra/docker/.env` values, as described above. Use this same configuration key for both EF commands and database tests; do not commit credentials.

The historical `InitialUserTeam`, `AddTeamMembership`, and `AddPlayerProfileAndRosterEntry` migrations, the additive `RenameUserToPerson` migration, and current model snapshot are committed in Infrastructure. For reference, these are the generation commands used from `apps/api` (do not rerun them on a checkout that already contains the migrations):

```powershell
dotnet ef migrations add InitialUserTeam --project src/SquadSync.Infrastructure --startup-project src/SquadSync.Api --context SquadSyncDbContext --output-dir Persistence/Migrations
dotnet ef migrations add AddTeamMembership --project src/SquadSync.Infrastructure --startup-project src/SquadSync.Api --context SquadSyncDbContext --output-dir Persistence/Migrations

dotnet ef migrations add AddPlayerProfileAndRosterEntry --project src/SquadSync.Infrastructure --startup-project src/SquadSync.Api --context SquadSyncDbContext --output-dir Persistence/Migrations
```

Before the first update, inspect the local database for pre-existing application tables. Stop if they conflict with `Users`, `Teams`, `TeamMemberships`, or the migration history; do not drop data or delete the named volume to resolve a conflict. When upgrading an existing Sprint 3 database, confirm its history contains `InitialUserTeam` and no conflicting membership schema. Review new migrations before applying them. Apply the committed migrations:

```powershell
dotnet ef database update --project src/SquadSync.Infrastructure --startup-project src/SquadSync.Api --context SquadSyncDbContext
dotnet ef migrations has-pending-model-changes --project src/SquadSync.Infrastructure --startup-project src/SquadSync.Api --context SquadSyncDbContext
```

`InitialUserTeam` creates `Users` and `Teams` with their required columns and primary keys, plus EF migration history. `AddTeamMembership` adds only `TeamMemberships` with an application-assigned primary key, required User/Team foreign keys with restrictive deletion, required readable-string `TeamRole`, and a unique `(UserId, TeamId)` index. Repeating `database update` is safe once the migrations are recorded.

`AddPlayerProfileAndRosterEntry` adds only `PlayerProfiles` and `RosterEntries`. Both use application-assigned Guid keys. Required foreign keys to `Users` and `TeamMemberships` have unique indexes and restrictive deletion, enforcing one optional dependent per principal. `DominantFoot` is an optional readable string and `RosterStatus` is a required readable string. Optional measurements use PostgreSQL `integer` for total height inches and unconstrained `numeric` for weight pounds, preserving the Domain's decimal precision without imposing a rounding rule. Optional jersey numbers use `character varying(3)` to preserve labels such as `007`. When upgrading the Sprint 4 baseline, confirm both earlier migrations are recorded and no conflicting profile or roster tables exist before applying the additive migration.

`RenameUserToPerson` renames `Users` to `People`, dependent `UserId` columns to `PersonId`, and the corresponding indexes and constraints. It preserves existing GUIDs, rows, relationships, uniqueness, and restrictive deletion. Earlier migration files retain their original terminology and are not rewritten. Inspect migration history before upgrading an existing database. The baseline for the Person rename is all three earlier migrations with no competing `People` table. Rollback only on disposable data. The opt-in `PersonRenameMigrationTests` creates an isolated schema in a rolled-back transaction, exercises upgrade/rollback/re-upgrade with pre-existing linked rows, compares all values and PostgreSQL object identities, and verifies uniqueness, foreign keys, and restrictive deletion.

Run the real PostgreSQL persistence tests explicitly:

```powershell
$env:SQUADSYNC_RUN_DATABASE_TESTS = "1"
dotnet test tests/SquadSync.IntegrationTests --filter "Category=Database"
Remove-Item Env:SQUADSYNC_RUN_DATABASE_TESTS
Remove-Item Env:ConnectionStrings__SquadSync
dotnet test
```

With opt-in enabled, missing `ConnectionStrings__SquadSync` fails the tests with a configuration message. The round-trip tests do not apply migrations: run the update first. The rename test applies scripts only inside its disposable schema. Each round-trip test uses an explicit transaction, persists its principals, clears tracking, and queries fresh entities through EF. The original test verifies Person, Team, and TeamMembership state, including the raw readable-string role. The profile test verifies nullable attributes, the raw dominant-foot string, and decimal measurement precision. The roster test verifies jersey formatting and the raw roster-status string. Each attempts a duplicate dependent with a different Id and requires a `DbUpdateException` caused by the expected PostgreSQL unique index. After that failure, its next database operation is rollback. It then clears tracking and confirms all its validation rows are absent. Transaction disposal also rolls back if an assertion fails. No test rows are committed. These are structural persistence tests; Player-role eligibility is enforced by the Application use case described below. Without opt-in, xUnit reports the database tests as skipped before any database connection is attempted.

## Development-only Person candidate search

`GET /api/people/candidates?q=Alex%20Player&limit=20` searches first name, last name and full display name case-insensitively in PostgreSQL. `q` is required, trimmed and 2–100 characters; `limit` defaults to 20 and must be 1–20. Search text is literal, including `%`, `_` and backslash. Invalid queries, limits and cursors return `400 ValidationProblemDetails`. No matches return `200` with empty `items` and a null `nextCursor`.

The response is `{ "items": [{ "personId": "<guid>", "firstName": "Alex", "lastName": "Player" }], "nextCursor": null }`. When `nextCursor` is non-null, URL-encode it and pass it unchanged as `cursor` with the same trimmed `q` to load more. Cursors are opaque continuation aids, not credentials; malformed, overlong (over 4096 characters), unsupported or query-mismatched tokens return a safe 400. Changing the limit between pages is allowed. There are no counts, numbered pages or snapshot guarantees.

Application owns validation, cursor handling and the narrow read port. Infrastructure filters, orders and projects in SQL, fetching at most `limit + 1` rows without OFFSET. Ordering and keyset comparisons both use PostgreSQL `lower(last name) COLLATE "C"`, `lower(first name) COLLATE "C"`, then Person ID. Cursor keys normally carry the database-normalized position; unusually long persisted names use a bounded Person-ID reference resolved within the same SQL query. If that referenced Person is removed between requests, continuation ends. Names remain unchanged in responses, and equal names remain distinct candidates with separate internal `personId` values; selection does not verify identity.

This route supplies the existing-Person picker in the [local web workspace](../web/README.md#add-player-smoke-check). It shares the trusted-loopback Development-only management mapping and exact-origin CORS policy. Unit and HTTP tests cover bounds, cursor round trips, minimal projection, Swagger and exposure. Intercepted Npgsql tests verify SQL filtering, ordering and bounds, and opt-in PostgreSQL tests verify literal matching and keyset pages, including equal names and long names.

## AddPlayerToRoster application use case

`SquadSync.Application.Rosters.AddPlayerToRoster.ExecuteAsync` accepts a new roster-entry Id, existing membership Id, optional jersey number, roster status, and cancellation token. It loads the membership through Application's `IRosterPersistence`, rejects missing or ended memberships with `RosterMembershipNotFoundException` and requires a current Player assignment, then constructs and persists a Domain `RosterEntry`. Domain constructor exceptions propagate unchanged; Application does not duplicate intrinsic validation. Successful execution returns the persisted entry.

Infrastructure's scoped `EfRosterPersistence` locks the current membership in a PostgreSQL transaction and rechecks the current Player assignment before insertion. The current-entry unique index and roster-entry ID constraint map to `RosterEntryConflictException`. Unrelated errors and cancellation propagate. When a caller supplies an explicit transaction, it owns rollback and disposal after failure.

Unit tests exercise the workflow without EF or HTTP. The opt-in `RosterUseCasePersistenceTests` verifies the registered adapter, round trip, and both conflict translations against PostgreSQL in rolled-back transactions. The HTTP workflow below reuses this behavior.

## Development-only roster creation and reads

`POST /api/teams/{teamId}/roster` accepts an existing `teamMembershipId`, nullable `jerseyNumber` (otherwise 1–3 ASCII digits, preserving leading zeros), and canonical string `rosterStatus`: `Active`, `Reserved`, or `Suspended`. Application generates the entry ID and enforces that the membership belongs to the route Team before the shared `AddPlayerToRoster` eligibility/write workflow runs. The original non-HTTP use case remains available.

Creation returns `201 Created` with a Location for `GET /api/teams/{teamId}/roster/{rosterEntryId}`. Both return `{ id, teamMembershipId, person: { id, firstName, lastName }, jerseyNumber, rosterStatus }`. The EF read projection includes only current entries with current memberships and Player assignments belonging to the route Team; it adds no persisted relationship or name columns. Invalid input returns `400 ValidationProblemDetails`; missing references and wrong-Team resources return safe `404 ProblemDetails`; non-Players and duplicates return safe `409 ProblemDetails`. The known membership foreign-key race becomes `RosterMembershipNotFoundException`; unrelated failures and cancellation propagate.

`GET /api/teams/{teamId}/roster` returns a `200 OK` array using the same `RosterEntryResponse` representation. It includes only current roster entries with current memberships and Player assignments in the requested Team, including Active, Reserved and Suspended entries. Unrostered Player memberships and non-Players are excluded. Results are ordered by Person last name, first name, then roster-entry ID. Nullable jersey numbers and leading zeros are preserved. Application checks Team existence separately: an existing Team with no roster entries returns `200 []`, a missing Team returns safe `404 ProblemDetails`, and a malformed or empty Team GUID returns `400 ValidationProblemDetails` before persistence access.

The Docker-independent `TeamRosterQueryTests` checks Npgsql translation of the Team/Player filters, joins and ordering without opening a database connection. Its opt-in PostgreSQL collection test verifies projection, all three statuses, exclusions, cross-Team isolation and identical-name ties with opposing membership/roster ID order. It rolls back every insert and verifies its rows are absent; run it with the database opt-in configuration above using `dotnet test --filter FullyQualifiedName~TeamRosterQueryTests`.

These controllers are mapped only in Development on trusted localhost, following the [accepted contract](../../docs/architecture/membership-roster-http-contract.md). Ordinary tests exercise real controllers with controlled persistence and EF error translation without PostgreSQL. The opt-in adapter projection test rolls back all writes. See the [complete local workflow](#local-person-to-roster-workflow) and [HTTP/PostgreSQL validation](#http-to-postgresql-validation) below.

## Development-only PlayerProfile API

`POST /api/people/{personId}/player-profile` explicitly creates one optional profile for an existing Person, without requiring a TeamMembership. Send `{}` for a blank profile or optional `dominantFoot` (`Left`, `Right`, `Both` or null), `heightInches` (positive integer or null) and `weightPounds` (positive decimal JSON number or null). Omitted fields remain null; IDs come from Application and the route. Client-supplied identity fields and quoted numbers are rejected.

Creation returns `201 Created` with `{ id, personId, dominantFoot, heightInches, weightPounds }` and a Location for `GET /api/people/{personId}/player-profile`. GET returns the same typed representation or safe `404 ProblemDetails` for a missing Person/profile. Invalid input returns `400 ValidationProblemDetails`; duplicate creation, including the known PostgreSQL unique-index race, returns safe `409 ProblemDetails`. The known Person foreign-key race returns 404; unrelated errors and cancellation propagate through existing safe HTTP conventions.

`PUT /api/people/{personId}/player-profile` fully replaces the three attributes on an existing profile and returns `200 OK` with the same `id` and `personId`. All three JSON property names are required; null explicitly clears a value. Missing properties or invalid values return 400; an absent Person/profile returns 404 without creating anything.

These routes are mapped only in Development for trusted localhost use, following the [accepted PlayerProfile contract](../../docs/architecture/player-profile-http-contract.md). Profiles are never created automatically by Person, membership or roster workflows. Application, real-controller HTTP and intercepted Npgsql adapter tests run without PostgreSQL; the opt-in [HTTP/PostgreSQL tests](#http-to-postgresql-validation) verify the persisted workflow.

### Local Person-to-profile workflow

Configure the existing local database connection and start the API in Development at `http://127.0.0.1:5050` using the setup above. These anonymous routes are for trusted localhost only. Swagger at `/swagger` describes POST/GET/PUT and their responses. **Successful manual POST and PUT requests persist changes**; use intentional development data. The automated tests below roll back their writes.

```powershell
$person = Invoke-RestMethod http://127.0.0.1:5050/api/people -Method Post -ContentType 'application/json' -Body '{"firstName":"Alex","lastName":"Profile"}'
$profileUrl = "http://127.0.0.1:5050/api/people/$($person.id)/player-profile"
# GET here returns 404: creating a Person does not create a profile.
$created = Invoke-WebRequest $profileUrl -Method Post -ContentType 'application/json' -Body '{"dominantFoot":"Right","heightInches":70,"weightPounds":152.5}'
$created.StatusCode # 201
$original = Invoke-RestMethod $created.Headers.Location # 200
$updated = Invoke-RestMethod $profileUrl -Method Put -ContentType 'application/json' -Body '{"dominantFoot":null,"heightInches":71,"weightPounds":null}'
$current = Invoke-RestMethod $profileUrl # 200; foot and weight are null, height is 71
$current.id -eq $original.id # True
$current.personId -eq $person.id # True
```

A second profile POST returns 409 without changing the profile. POST `{}` explicitly creates a blank profile; PUT `{}` returns 400 because all property names are required. PUT never creates a missing profile. No membership is required, and memberships on multiple Teams share this single Person-level profile; jersey numbers and roster status stay on each Team's roster entry.

## Participation migration

`20261209175507_RetainTeamParticipation` follows `RenameUserToPerson`. Apply it using the same versioned EF command above. It keeps existing nullable end timestamps unset and backfills membership join, role assignment and roster addition times from the same PostgreSQL migration transaction timestamp. The timestamp records the migration baseline. Existing Person, Team, membership, roster and profile IDs are preserved. Each prior role receives a new assignment ID. PostgreSQL enforces restrictive foreign keys, period ordering and partial unique indexes for current records.

Use an explicitly selected disposable database when validating. Test a fresh update and an upgrade from `20261009150000_RenameUserToPerson` with legacy rows. Compare retained IDs, roles and UTC timestamps. Run `dotnet ef migrations has-pending-model-changes --project src/SquadSync.Infrastructure --startup-project src/SquadSync.Api` from `apps/api`. The downgrade rejects ended periods and memberships with zero or multiple assignments. Use a pre-upgrade backup when recovery needs the exact prior state.

## Explicit Development demo seed

After starting local PostgreSQL, configuring `ConnectionStrings__SquadSync`, and applying the committed migrations above, intentionally seed the database from `apps/api`:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/SquadSync.Api -- --seed-demo=true
```

In a POSIX-compatible shell, use `ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/SquadSync.Api -- --seed-demo=true`.

The command persists the scenario and exits without starting the HTTP server. It rejects Production and Staging before database access. Ordinary API startup, migration commands, and ordinary tests do not seed. Missing database configuration or migrations cause failure; the command does not apply migrations, reset the database, delete rows, or update existing data.

The scenario is **SquadSync Demo FC**, with four represented people (Casey Coach Demo, Morgan Manager Demo, Alex Player Demo, and Sam Player Demo), Coach/Manager/Player memberships, two PlayerProfiles, and two player-only RosterEntries: jersey `007` / Active and `12` / Reserved. The seed records independent fixed roles and UTC participation starts. Roster insertion uses the same locked PostgreSQL eligibility check as standalone roster creation.

All seed identifiers use the reserved `11100000-0000-0000-0000-` prefix: Team suffix `000000000001`, People `000000000011`–`000000000014`, memberships `000000000021`–`000000000024`, profiles `000000000031`–`000000000032`, roster entries `000000000041`–`000000000042`, and fresh-seed assignments `000000000051`–`000000000054`. Upgraded seed rows retain the assignment IDs created by the migration. Inspect these rows using your PostgreSQL client. Running the same command again leaves row counts unchanged. Missing demo rows are added; conflicting existing seed identifiers or unique relationships fail and roll back the command's transaction, preserving existing and unrelated data. Concurrent invocations may encounter a database uniqueness conflict; rerun after the other invocation completes.

The opt-in `DevelopmentDemoSeedTests` verifies first-run contents, rerun idempotence, Player-only roster membership, unrelated-row preservation, conflict rejection, and ordinary startup without seeding. Like the other database tests, it rolls back its transaction and leaves no demo rows behind; only an intentional successful seed command commits the demo scenario. Non-Development rejection is also tested without a database.

## Run the API

From `apps/api`, start the API in Development on a fixed local port. In PowerShell:

```bash
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/SquadSync.Api --launch-profile local
```

In a POSIX-compatible shell, use `ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/SquadSync.Api --launch-profile local` instead. The committed `local` launch profile selects Development and binds only `127.0.0.1:5050`. Without launch profiles (`--no-launch-profile`), ASP.NET Core defaults to Production when no environment is set; supply `--urls http://127.0.0.1:5050` explicitly for any local run. Do not override the listener with a wildcard or LAN address.

When running in Development, use:

- Liveness check: <http://127.0.0.1:5050/health> (HTTP 200 while the API is running, even when PostgreSQL is unavailable)
- Readiness check: <http://127.0.0.1:5050/health/ready> (HTTP 200 when PostgreSQL accepts connections; HTTP 503 when it is unavailable)
- Swagger UI: <http://127.0.0.1:5050/swagger>

Swagger is enabled only in the Development environment. Serilog writes structured logs to the console only.

After confirming both health endpoints return HTTP 200, stop PostgreSQL with `docker compose down` in `infra/docker/` and check again: `/health` remains HTTP 200 while `/health/ready` returns HTTP 503. Start PostgreSQL again and readiness should return HTTP 200. This is a manual, database-backed smoke check; it is separate from `dotnet test`.

## HTTP conventions and local access boundary

MVC controllers are mapped only inside the Development environment gate in `Program.cs`, including the People and Teams controllers. Staging and Production expose no controller routes. `/health` and `/health/ready` remain mapped in every environment, and Swagger remains Development-only.

Management endpoints are anonymous until an authentication and authorization design is implemented. Run them only in a trusted local environment, bind to IPv4 loopback (`127.0.0.1`), and do not expose them on public networks. The environment gate is an interim route restriction, not a production security mechanism. A `PersonId` or `TeamRole` does not establish caller authority; see [ADR 0006](../../docs/adr/0006-represented-person-identity-api-contract.md).

### Local browser CORS and listener verification

The named `LocalDevelopmentManagement` CORS policy is registered only in Development and enabled on the management controllers using attributes and CORS middleware after routing. There is no default policy. Health and Swagger endpoints receive no CORS permission. The exact allowed browser origin is `http://127.0.0.1:3000`, with only `GET`/`POST` and the `Accept`/`Content-Type` request headers allowed. No wildcard origins, credentials, cookies, or authorization headers are enabled. `localhost:3000`, HTTPS, port 3001 and LAN origins are not approved.

CORS controls browser access to responses; it does not authenticate callers, prevent direct HTTP clients, or block writes (including simple browser requests). The method/header allow-list governs preflight permission. Loopback binding and the Development route gate remain separate requirements.

The shared controller policy permits JSON POST preflights for People, Memberships, Rosters and Player Profiles as well as Teams from this trusted origin. This is browser permission, not user authorization. Controllers are mapped only in Development; the policy does not expose management routes in Staging or Production. A cross-origin POST with `Content-Type: application/json` is not a simple request, so the browser first sends OPTIONS naming method `POST` and header `content-type`. Both must be allowed: permitting Content-Type alone would still leave POST blocked.

Start the API with the `local` launch profile above and the web app with [`pnpm dev`](../web/README.md#install-and-run). In another PowerShell terminal, inspect both actual listeners:

```powershell
Get-NetTCPConnection -State Listen -LocalPort 5050,3000 |
  Select-Object LocalAddress, LocalPort, OwningProcess
```

Expect only `127.0.0.1` for both ports. Stop if either listener uses `0.0.0.0`, `::`, or a LAN address. An HTTP response with CORS headers is not proof of safe binding. The launch profile is a local development default, not enforcement against explicit environment/command-line overrides.

With the local PostgreSQL connection configured and migrations applied, open `http://127.0.0.1:3000`, then run in that page's browser developer console:

```javascript
const response = await fetch("http://127.0.0.1:5050/api/teams", {
  credentials: "omit",
  headers: { Accept: "application/json" },
});
console.log(response.status, await response.json()); // 200 and a Team array (possibly [])
```

In the Network panel, confirm request `Origin: http://127.0.0.1:3000` and response `Access-Control-Allow-Origin: http://127.0.0.1:3000`, with no `Access-Control-Allow-Credentials`. This GET normally needs no preflight. Repeat from `http://localhost:3000` to verify the browser rejects access and the API response has no allow-origin header. Do not widen the policy to fix a different hostname or an occupied port.

To inspect preflight without performing a write, use PowerShell:

```powershell
$headers = @{ Origin = 'http://127.0.0.1:3000'; 'Access-Control-Request-Method' = 'GET'; 'Access-Control-Request-Headers' = 'accept' }
(Invoke-WebRequest http://127.0.0.1:5050/api/teams -Method Options -Headers $headers).Headers
$headers['Access-Control-Request-Method'] = 'POST'
$headers['Access-Control-Request-Headers'] = 'content-type'
(Invoke-WebRequest http://127.0.0.1:5050/api/teams -Method Options -Headers $headers).Headers
$headers['Access-Control-Request-Method'] = 'PUT'
(Invoke-WebRequest http://127.0.0.1:5050/api/teams -Method Options -Headers $headers).Headers
```

The allowed GET and JSON POST preflights return 204, the exact allowed origin, methods `GET,POST`, headers `Accept,Content-Type`, and no credential header. Unsupported methods/headers may also return 204 with the policy's allow-list; browsers reject them because the requested method/header is missing from that list (for example, PUT above). A 204 alone does not mean permission. `CorsEndpointTests` verifies these cases, rejected origins, health/Swagger exclusion, and management GET/POST/OPTIONS returning 404 in Staging and Production without permissive headers. In-process tests do not verify real socket binding or browser enforcement; record those manual observations separately. The live browser JSON POST check is deferred to the Sprint 11 local smoke with the Create Team form; these preflight commands do not create data.

Controllers use `[ApiController]` and request validation attributes. MVC automatically returns HTTP 400 `ValidationProblemDetails` for malformed JSON and invalid models. Return `NotFound()` when the Application use case indicates an absent resource; MVC supplies standard HTTP 404 `ProblemDetails`. Unexpected exceptions use the built-in exception handler and `AddProblemDetails` in every environment, including Development, returning a generic HTTP 500 response without exception details, stack traces, or credentials. Aborted requests follow ASP.NET Core's cancellation handling rather than being converted into HTTP 500 errors. Health responses retain their existing format.

## Development-only People API

With local PostgreSQL configured and committed migrations applied, `POST /api/people` accepts `{"firstName":"Alex","lastName":"Player"}`. Application's `CreatePerson` generates a GUID and constructs a Domain `Person`, which trims both names. Infrastructure's scoped `EfPersonPersistence` saves it through the Application-owned `IPersonPersistence` port. The response is HTTP 201 with `{"id":"<generated-guid>","firstName":"Alex","lastName":"Player"}` and a `Location` pointing to `/api/people/<generated-guid>`.

`GET /api/people/{id}` invokes `GetPerson` and returns the same response shape with HTTP 200, or standard HTTP 404 ProblemDetails when absent. Missing, null, empty, or whitespace-only names, malformed JSON, incorrect field types, and malformed GUIDs return HTTP 400 ValidationProblemDetails. Request attributes enforce required input; Domain remains the owner of name invariants and normalization. Application translates Domain name failures to `PersonValidationException`, which the controller maps to a validation problem without catching persistence failures.

Application unit tests use a fake port without HTTP or EF. Ordinary People HTTP tests use test-only persistence across requests; they prove orchestration and the Development boundary. The [opt-in HTTP database tests](#http-to-postgresql-validation) add real PostgreSQL round trips. Creation establishes no account, membership, or owner authority.

## Development-only Team API

With local PostgreSQL configured and committed migrations applied, `POST /api/teams` accepts `{"name":"SquadSync FC"}`. Application's `CreateTeam` generates a GUID and constructs a Domain `Team`, which trims the name. Infrastructure's scoped `EfTeamPersistence` saves it through the Application-owned `ITeamPersistence` port. The response is HTTP 201 with `{"id":"<generated-guid>","name":"SquadSync FC"}` and a `Location` pointing to `/api/teams/<generated-guid>`.

`GET /api/teams/{id}` invokes `GetTeam` and returns the same response shape with HTTP 200, or standard HTTP 404 ProblemDetails when absent. Missing, null, empty, or whitespace-only names, malformed JSON, incorrect field types, and malformed GUIDs return HTTP 400 ValidationProblemDetails. Domain owns name validation and normalization; Application translates Domain name failures to `TeamValidationException`, which the controller maps to a validation problem. Persistence failures propagate to the existing exception handler.

`GET /api/teams` invokes `GetTeams` and returns HTTP 200 with an array of the same `{ id, name }` representation, or `[]` when no Teams are stored. Application's `ITeamQueries` port returns only Team IDs and names; `EfTeamPersistence` projects these fields without tracking and orders by name, then ID using PostgreSQL ordering. This collection supports local workspace selection and includes all stored Teams without pagination or account-based discovery. It is advertised in Development OpenAPI and remains unavailable outside Development alongside the other management endpoints.

Application unit tests run without HTTP or EF. Ordinary Team HTTP tests exercise the real controller and use cases with test-only persistence and verify that all Team routes return 404 in Staging and Production while health endpoints remain mapped. `TeamCollectionQueryTests` verifies Npgsql projection and ordering without a database connection. `TeamCollectionHttpPersistenceTests` adds an opt-in real PostgreSQL collection read with duplicate-name ordering and unchanged-data checks inside the [transactional HTTP database fixture](#http-to-postgresql-validation). Creation establishes no membership or owner authority and leaves the existing Team schema unchanged.

## Development-only Membership API

The [Sprint 13 contract](../../docs/architecture/membership-roster-http-contract.md#sprint-13-participation-contract) defines `POST /api/teams/{teamId}/memberships` with `{"personId":"<existing-person-guid>","teamRoles":["Coach","Player"]}`. The Team and Person must exist. Supply an explicit array of distinct canonical names from `Owner`, `Coach`, `AssistantCoach`, `Manager`, `Player`, and `Viewer`. Use `[]` for zero roles. The membership and its initial role assignments commit atomically.

POST returns typed HTTP 201 with `{ id, teamId, person: { id, firstName, lastName }, roleAssignments: [{ id, teamRole }] }`. Its Location points to `GET /api/teams/{teamId}/memberships/{membershipId}`, which returns the same representation. Infrastructure joins the existing Person data and scopes the lookup by both Team and membership IDs; missing, ended and wrong-Team memberships return 404. Roles use JSON strings on these endpoints without changing global enum serialization.

Malformed/missing/empty IDs, malformed JSON, missing roles, numeric roles and noncanonical names return 400 ValidationProblemDetails. Missing references return 404; duplicate Person/Team associations return 409 ProblemDetails. `EfMembershipPersistence` translates only the known PostgreSQL association uniqueness and reference foreign-key constraints, including write races. Unrelated failures and cancellation propagate to the existing safe HTTP conventions. Caller-owned transactions must roll back after failed writes.

`GET /api/teams/{teamId}/memberships` returns each current membership once, including roleless members and unrostered Players, ordered by Person last name, first name, then membership ID. An existing Team with no memberships returns `200 []`; a missing Team returns 404. The roster list includes only Players with an existing RosterEntry.

Application tests use fake ports. Membership HTTP tests exercise real controllers and use cases with controlled persistence, including cancellation, sanitized failures and Staging/Production route absence. Database-independent EF tests verify the existing unique mapping and exercise exception filters through a SaveChanges interceptor. Opt-in adapter and [HTTP database tests](#http-to-postgresql-validation) verify real projection, team scoping and duplicate translation in rolled-back transactions.

## Atomic Add Player (Development only)

The owner-approved [issue #215](https://github.com/bbubb/squadsync/issues/215) adds `POST /api/teams/{teamId}/roster/players`. Use exactly one of these bodies:

```json
{"newPerson":{"firstName":"Alex","lastName":"Player"},"jerseyNumber":"007","rosterStatus":"Active"}
```

```json
{"personId":"<existing-person-guid>","jerseyNumber":null,"rosterStatus":"Reserved"}
```

The route supplies TeamId; Application generates Person (when needed), membership and roster IDs. Names follow existing Person validation and trimming. `rosterStatus` is required and exactly `Active`, `Reserved` or `Suspended`; jersey number is null or a string of 1–3 ASCII digits, preserving leading zeros. This operation creates no PlayerProfile or Account.

Add Player creates or reuses the current membership, creates a Player assignment if needed, and inserts a current roster entry in one transaction. Other assignments are preserved. Success returns `201 Created` with the existing roster representation and retrievable `Location: /api/teams/{teamId}/roster/{rosterEntryId}`.

Malformed JSON/GUIDs, empty IDs, missing/both Person variants and invalid names/roster fields return `400 ValidationProblemDetails`. Missing Team or referenced Person returns `404 ProblemDetails`. Current roster duplicates and known uniqueness conflicts return safe `409 ProblemDetails`. Known Person/Team foreign-key races map to 404; a disappearing roster membership maps to 409. Unrelated database failures and cancellation propagate through the existing HTTP conventions.

Application owns orchestration and eligibility through the focused `IAddPlayerPersistence` / `IAddPlayerTransaction` port. Infrastructure holds one EF/PostgreSQL transaction across reference reads, Person, membership, role assignment and roster writes. Any failure rolls back the new rows. An externally owned transaction uses an operation savepoint; successful release does not commit the caller's transaction. There are no automatic retries or idempotency keys: if a response is lost after commit, reconcile stored state before submitting again. The endpoint uses the existing exact-origin Development CORS policy and is unmapped in Staging/Production.

`AddPlayerTests` and `AddPlayerEndpointTests` cover Application/HTTP behavior and Swagger. Opt-in `AddPlayerHttpPersistenceTests` proves both variants across separate requests, membership reuse, no automatic profile, rejection preservation, a deterministic stale-read uniqueness interleaving and rollback after an actual roster insert constraint failure. `AddPlayerPersistenceTests` additionally verifies owned-transaction rollback, known exception filters, unrelated failures and cancellation. These use the database configuration below, preserve complete-row fingerprints, and leave no durable test writes. Constraint-race interleavings are deterministic; they are not a load/concurrency stress test.

## Local Person-to-roster workflow

**Development on trusted localhost only.** There is no authentication or authorization. Configure `ConnectionStrings__SquadSync` using your ignored local settings, confirm the committed migrations are applied, then start the API with the Development/localhost command above. Swagger at `/swagger` describes People, Teams, memberships and roster routes, including their response contracts. Do not expose this listener on a public network.

In PowerShell:

```powershell
$person = Invoke-WebRequest http://127.0.0.1:5050/api/people -Method Post -ContentType 'application/json' -Body '{"firstName":"  Alex ","lastName":" Player "}'
$person.StatusCode # 201
$person.Headers.Location # http://127.0.0.1:5050/api/people/<generated-guid>
Invoke-RestMethod $person.Headers.Location
# { "id": "<generated-guid>", "firstName": "Alex", "lastName": "Player" }

$team = Invoke-WebRequest http://127.0.0.1:5050/api/teams -Method Post -ContentType 'application/json' -Body '{"name":"  SquadSync FC "}'
$team.StatusCode # 201
Invoke-RestMethod $team.Headers.Location
# { "id": "<generated-guid>", "name": "SquadSync FC" }

$personId = ($person.Content | ConvertFrom-Json).id
$teamId = ($team.Content | ConvertFrom-Json).id
$membershipBody = @{ personId = $personId; teamRoles = @('Player') } | ConvertTo-Json
$membership = Invoke-WebRequest "http://127.0.0.1:5050/api/teams/$teamId/memberships" -Method Post -ContentType 'application/json' -Body $membershipBody
$membership.StatusCode # 201
Invoke-RestMethod $membership.Headers.Location # 200, includes Person and the current Player assignment

$membershipId = ($membership.Content | ConvertFrom-Json).id
$rosterBody = @{ teamMembershipId = $membershipId; jerseyNumber = '007'; rosterStatus = 'Active' } | ConvertTo-Json
$entry = Invoke-WebRequest "http://127.0.0.1:5050/api/teams/$teamId/roster" -Method Post -ContentType 'application/json' -Body $rosterBody
$entry.StatusCode # 201
Invoke-RestMethod $entry.Headers.Location # 200, jerseyNumber remains the string '007'
Invoke-RestMethod "http://127.0.0.1:5050/api/teams/$teamId/memberships" # 200, all roles
Invoke-RestMethod "http://127.0.0.1:5050/api/teams/$teamId/roster" # 200, rostered Players only
```

Each POST returns 201 and a retrievable Location; individual and list GETs return 200. Manual successful POST requests **persist records**; use intentional development data. No login account or automatic Owner membership is created. A current Player assignment without a current RosterEntry appears only in membership reads. Standalone roster creation requires a current Player assignment. Connected Add Player can add it alongside an existing staff role. Roster statuses are exactly `Active`, `Reserved`, or `Suspended`; jersey numbers are null or strings of 1–3 ASCII digits.

Repeating either membership or roster POST returns safe 409 ProblemDetails, as does rostering a non-Player. Wrong-Team membership/roster reads or roster creation return 404; malformed IDs, noncanonical status names (for example `active`), numeric statuses and invalid jerseys return 400 ValidationProblemDetails with an `errors` object. Failed requests leave data unchanged. Use the opt-in tests below to verify these cases without leaving demo records.

## HTTP-to-PostgreSQL validation

Use a disposable local database with all committed migrations applied, including `20261209175507_RetainTeamParticipation`, and the expected `public` schema. The HTTP workflow tests fail before writes on unexpected migration history or mapped columns, types or nullability. They leave the `public` schema in place. Set `ConnectionStrings__SquadSync` explicitly and run from `apps/api`:

```powershell
$env:SQUADSYNC_RUN_DATABASE_TESTS = "1"
dotnet test tests/SquadSync.IntegrationTests --filter "Category=Database"
Remove-Item Env:SQUADSYNC_RUN_DATABASE_TESTS
Remove-Item Env:ConnectionStrings__SquadSync
dotnet test
```

`PeopleTeamsHttpPersistenceTests`, `MembershipRosterHttpPersistenceTests` and `PlayerProfileHttpPersistenceTests` supply the explicit local connection to an in-process Development test host, retaining the real Person/Team/Membership/Roster/Profile persistence adapters. Each sequential POST, GET and PUT uses a distinct scoped EF context enlisted in one test-owned connection/transaction. The membership/roster flow covers retrievable Locations, both ordered collections, all statuses, leading-zero/nullable jerseys, staff eligibility, unrostered Players and cross-Team isolation. The profile flow covers explicit blank creation without membership, full replacement, decimal precision, selective/all-null clearing, stable identity, two-Team sharing, and absence of automatic profiles or duplicate roster entries. Each rejected 400/404/409 request is checked for safe ProblemDetails and unchanged complete-row fingerprints inside the transaction, including real duplicate inserts in the membership/roster tests.

A separate connection verifies server writes remain uncommitted. The host is disposed and the transaction rolls back in `finally`, including after deliberately injected assertion failures in all three workflows. Complete ordered-row SHA-256 fingerprints verify all six application tables and migration history are unchanged after success and failure. Existing/demo records need not be absent and are never edited or deleted by these HTTP tests. The complete `Category=Database` suite also includes the existing isolated migration, seed and adapter tests; use the full command above, not only the new class filter.

Run against an idle local database. The HTTP workflow tests briefly lock application tables against concurrent writes and fail after five seconds if a lock cannot be acquired. They roll back fixture writes in `public`. The concurrent participation test commits temporary rows in its own generated schema so independent connections can observe them, then drops that schema. Ordinary tests remain database-independent. `SwaggerEndpointTests` verifies the Development OpenAPI routes and documented responses without PostgreSQL.

## Persistence and application scope

Infrastructure uses EF Core with Npgsql, maps the `Person`, `Team`, `TeamMembership`, `PlayerProfile`, and `RosterEntry` domain entities, and owns their migrations. The [local web workspace](../web/README.md) uses the Development API for Team selection and creation, roster and membership reads, candidate search, and atomic Add Player. Authentication and Soccer-Subber integration remain future work.

## References

- [Project Roadmap](../../docs/planning/project-roadmap.md)
- [System Overview](../../docs/architecture/system-overview.md)
- [Domain Model](../../docs/architecture/domain-model.md)
- [Testing Strategy](../../docs/agentic-workflow/workflow/testing-strategy.md)
- [Coding Standards](../../docs/agentic-workflow/workflow/coding-standards.md)
