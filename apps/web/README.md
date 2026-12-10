# SquadSync Web

The local SquadSync workspace shell uses Next.js App Router, React, strict TypeScript, and Tailwind CSS. It has a responsive layout, semantic navigation, and a keyboard skip link. The workspace loads stored Teams through the typed API query. Each Team links to its canonical Overview at `/teams/[teamId]`, displaying its real name, ID, roster-entry total and membership total with an All Teams return path. The existing sidebar separates global Workspace navigation from selected-Team navigation and adapts to a wrapping bar on narrow screens. Roster links to `/teams/[teamId]/roster`, showing stored player names, jersey numbers and statuses. Members links to `/teams/[teamId]/members`, showing represented people, their current Team role assignments, and an explicit zero-role state separately from the player roster and authenticated permissions. Create Team opens `/teams/new`, submits a name to the Development API, and selects the created Team. Add Player opens inline on the selected Team's Roster. It can create a Person from a first and last name or select an existing Person through a bounded name search. The Development API creates or reuses the current membership, assigns Player when needed, and adds the roster entry in one operation, and the web app refreshes the selected Team's Roster and Members data.

Each roster row links to `/teams/[teamId]/roster/[rosterEntryId]`. Player details use the individual Team-scoped roster GET for the represented Person name, jersey number, and roster status. Back to Team roster works from a direct link or reload.

## Prerequisites

- Node.js **26.13.0** (also pinned in `.node-version` and `package.json`).
- pnpm **12.16.1** (pinned in `package.json`). With the required Node version active, install it using `npm install --global pnpm@12.16.1` if needed.

Verify `node --version` and `pnpm --version` before installing. `.npmrc` enforces the declared engines. Use a version manager or the [official Node.js download](https://nodejs.org/en/download); a system-wide runtime change is not required.

## Install and run

From the repository root:

```powershell
cd apps/web
pnpm install --frozen-lockfile
pnpm dev
```

Open <http://127.0.0.1:3000>. Stop with `Ctrl+C`. The development script explicitly binds to IPv4 loopback; keep that hostname. For API browser calls, keep port 3000 available: the API permits only the exact origin `http://127.0.0.1:3000`. A shell-only run on port 3001 has no API CORS permission; do not widen the policy to accommodate it.

Rendering the shell needs no API, PostgreSQL, remote fonts, or credentials. Loading real Teams requires the local Development API and its PostgreSQL database. Browser requests go directly to the API without a web proxy. The default loopback API URL needs no environment override.

For a manual cross-origin API check, start the API's loopback `local` launch profile and follow the [API CORS and listener verification](../api/README.md#local-browser-cors-and-listener-verification). It includes listener inspection and a browser-console Team-list GET from this origin. CORS is not authentication or a network access control; anonymous management routes remain Development-only. Opening the workspace now automatically reads `GET /api/teams`.

## Quality checks and local preview

```powershell
pnpm format:check
pnpm lint
pnpm api:check
pnpm typecheck
pnpm test
pnpm build
pnpm start
```

Run these checks from `apps/web` in any editor or terminal. Use `pnpm format` to apply formatting before committing; `format:check` reports differences without changing files. Prettier owns formatting (two spaces, double quotes, semicolons, trailing commas, 100-column wrapping and LF endings), including CSS with Tailwind directives. It preserves utility-class order. ESLint uses the Next.js Core Web Vitals and TypeScript presets, with formatting rules disabled through `eslint-config-prettier`; warnings fail the lint gate. TypeScript errors and test failures are reported by their own commands.

`pnpm test` runs Vitest once with React Testing Library and jsdom. Shell and Team journey tests check keyboard access, loading, empty results, failure/retry, distinct Team links, route-selected identity with fresh caches, and malformed/unknown IDs. Fetch is mocked; tests resolve the actual Team page with route params but do not run a browser router. It requires no API or database. jsdom does not verify browser fragment-focus movement, CSS visibility or responsive layout; retain the browser checks below. Run `pnpm exec vitest` for watch mode while authoring tests.

The [Web CI workflow](../../.github/workflows/web-ci.yml) runs on ordinary pull request events and pushes to `main` even when the diff contains no web changes. Its GitHub Actions check is named `Format, lint, typecheck, test, and build web`. It reads the exact Node and pnpm versions from `.node-version` and `package.json`, installs with `pnpm install --frozen-lockfile`, then runs format check, lint, generated API type check, typecheck, tests and build in that order. Each check has its own step. It needs no services or secrets and performs no deployment. The API workflow runs independently on the same events.

`typecheck` generates Next.js route types before strict TypeScript compilation, including on a fresh checkout. `build` produces the production build; `start` previews it at <http://127.0.0.1:3000> using loopback binding. This is a local preview, not deployment authorization.

Check both a desktop and narrow phone viewport, keyboard Tab navigation, the visible focus indicator, and the first “Skip to content” link. Confirm that the page fits without horizontal scrolling and that Team cards and retry/return controls remain usable. Check long Team names and distinct IDs for Teams sharing a name.

While the server runs, verify the listener in another PowerShell terminal (adjust the port if changed):

```powershell
Get-NetTCPConnection -State Listen -LocalPort 3000 |
  Select-Object LocalAddress, LocalPort, OwningProcess
```

Expect `127.0.0.1`, not `0.0.0.0` or `::`. Keep the app local: do not change the hostname, add a tunnel/proxy, or expose it on a LAN. Later API integration must preserve the Development-only API boundary in [ADR 0007](../../docs/adr/0007-web-foundation-architecture.md#local-development-boundary); the API is not started or reconfigured by these commands.

Generated OpenAPI types, the API client, and TanStack Query were introduced by [#166](https://github.com/bbubb/squadsync/issues/166); the Team-selection journey is scoped by [#167](https://github.com/bbubb/squadsync/issues/167).

## Manual Team journey smoke check

Before final approval, the repository owner must perform this environment-dependent check:

1. Follow the [API PostgreSQL setup and demo-seed instructions](../api/README.md#local-postgresql-smoke-check). Use existing local Teams or the documented explicit demo seed; do not delete existing data. Start the API with its `local` launch profile in Development.
2. Run `pnpm dev` here, then inspect both listeners:

   ```powershell
   Get-NetTCPConnection -State Listen -LocalPort 3000,5050 |
     Select-Object LocalAddress, LocalPort, OwningProcess
   ```

   Both must report `127.0.0.1`. Keep the exact web origin `http://127.0.0.1:3000`; do not widen CORS or bind to a LAN address.

3. Open that origin. Observe stored Team names and IDs matching `GET http://127.0.0.1:5050/api/teams`. Select a Team with the keyboard, verify its URL, name and ID, then open that URL directly and reload. In browser Network, confirm each fresh detail load requests `GET /api/teams/{id}` for Team identity without `GET /api/teams`. Use All Teams, browser Back and Forward to verify return/navigation behavior and the Workspace current-page indication.
4. Open `/teams/not-a-team` and `/teams/00000000-0000-0000-0000-000000000000` (assuming that ID is absent). Expect an invalid-link message without an API request for the malformed ID, and a Team-not-found message after HTTP 404 for the absent ID. Verify a keyboard-accessible All Teams return path in both cases.
5. Stop the API and reload a known Team detail URL, then the workspace. Observe loading followed by failure and Try again, rather than not-found or an empty collection. Restart the API, retry with the keyboard, and confirm recovery. Check the true empty workspace state only against an already empty local database; do not erase records to manufacture it.
6. Choose Create Team from the workspace (also available with an empty collection). At `/teams/new`, submit a blank or spaces-only name: expect feedback, focus on the name input, and no POST. Check Tab order through the name, submit and Cancel controls; Cancel returns to `/` without creating anything.
7. Create a uniquely named local test Team with surrounding spaces. In Network, expect one `POST /api/teams` with the trimmed name and HTTP 201, even after rapid submission. The button and input are disabled while pending. Confirm navigation to `/teams/{id}` using the response ID and a detail GET showing the real name. Return with All Teams and confirm the refreshed list includes it. The new Team has no members or roster entries; no Owner assignment or authenticated identity is implied. Keep the new record; do not delete existing data.
8. Stop the API, submit another name, and verify an understandable error with the input preserved and retry available. Restart the API and retry deliberately. Check HTTP 400 feedback with a browser request override/mock if available; do not modify the API or existing data to force a rejection.
9. On a selected Team, confirm Overview in the existing sidebar points to `/teams/{id}` and announces the current page. Roster must link to `/teams/{id}/roster`; Members must link to `/teams/{id}/members` and identify the current page only on that route. Check roster-entry and membership totals against their respective API responses; totals include all statuses/roles, and empty collections show zero with clear empty text. Switch Teams, open a deep link and reload: identity and totals must belong to the URL's Team. With a browser request override/mock, fail one summary request, verify that the other summary remains usable, then retry with the keyboard. A failed read must not display a zero count.
10. Open Roster with the keyboard, reload its deep link, and check the selected Team name/ID and Roster current-page indication. Compare names, jersey strings (including leading zeros), missing jerseys (Not assigned), and statuses with `GET /api/teams/{id}/roster`. Distinct same-name players must remain separate. Check an existing empty Team for "No roster entries yet for this Team." without deleting data. Stop the API and reload, then restart and use Retry roster with the keyboard. Verify Overview, All Teams, browser Back/Forward, and switching Teams never show another Team's players. Verify Add Player opens on this Team and the roster list remains available for review.
11. Open Members with the keyboard, reload its deep link, and compare represented Person names and all Team role labels with `GET /api/teams/{id}/memberships` (AssistantCoach displays as Assistant Coach). Same-name people must remain separate. Check an existing empty Team for "No members yet for this Team." without deleting data. Stop the API and reload, then restart and use Retry members with the keyboard. Verify Overview, Roster, All Teams, browser Back/Forward, and switching Teams preserve the correct Team context and current-page indication. Membership is separate from player roster participation; displayed roles, including Owner, grant no authority to the browser user. There must be no invite or role-edit controls.
12. Check desktop and narrow phone viewports, long names, Tab/Enter navigation, visible focus, the skip link, and absence of horizontal scrolling. Confirm that global Workspace and selected-Team navigation share one sidebar, become usable compact navigation on phones, and that the Add Player form and roster fit without horizontal scrolling. All Teams and browser Back/Forward should restore the appropriate workspace/Overview current-page indication.

Automated fetch-mocked tests and CI do not replace this real browser-to-API-to-PostgreSQL and responsive-layout review.

### Player detail smoke check

1. Open a Team roster with synthetic data. Tab to a player name and press Enter. Confirm the URL contains the roster-entry ID and the selected Team remains visible. Compare the name, jersey string, and status with the individual roster GET.
2. Open that URL directly and reload it. Use browser Back and Forward after following a roster link, then activate Back to Team roster with the keyboard. At about 390px wide, verify the link focus indicator, legible details, and no horizontal scrolling.
3. Keep the roster-entry ID and substitute a different existing Team ID. Confirm a 404 and the same safe missing-entry message as for an unknown roster-entry ID. Substitute a malformed or all-zero roster-entry ID and confirm an invalid-link message without an individual roster GET.

### Add Player smoke check

Use the loopback services above with disposable local data. Create two synthetic Teams and enough same-name People to exercise a second page of candidate results.

1. At about 390px wide, open the target Team's Roster. Tab to Add Player and press Enter. Verify focus moves to the form heading, labels and options are keyboard accessible, and the form fits without horizontal scrolling. Cancel returns focus to Add Player.
2. Choose Create New Person and enter a first and last name, jersey `007`, and Reserved status. Submit and check Network for one `POST /api/teams/{teamId}/roster/players` and a 201. Confirm the form closes, focus returns to Add Player, and the roster displays the new player, jersey and status.
3. Choose Select Existing Person. Verify one character sends no candidate request. Search the shared name, use Load more, and verify same-name records stay separate and require an explicit choice. Change the query to reset the results and selection, then look up and add an existing Person. Check the request contains the selected `personId` and omits `newPerson`. Try adding that Person again to see the conflict feedback and retained selection.
4. Search for an absent name and verify the no-match message. Add a Person with an existing unrostered Player membership and check that the response reuses the membership ID. Add an existing Coach. Expect HTTP 201 and verify that the same membership displays both Coach and Player and that the Person appears in Roster.
5. Open Members and Overview. Compare the current role assignments and totals with the API responses. Verify a current member counts once regardless of role count, including a roleless member. Confirm that the other Team's roster and totals stayed the same. Reload to verify the rows persist.
6. Open Members and Overview to warm their caches, then return to Roster. Use browser request interception to drop the response after the Add Player POST commits. Verify the form preserves the input, blocks resubmission, and sends no automatic second POST. Choose Refresh roster to reveal the saved player. Open Members and Overview without reloading the document to verify current roles and updated totals. Check the other Team’s counts again.

## API contract and local configuration

`openapi/squadsync.json` is a reviewed snapshot of Development Swagger. `src/lib/api/schema.d.ts` is generated with pinned `openapi-typescript` **7.13.0**; do not edit it or handwrite matching DTOs. The Team collection is `GET /api/teams`, returning an array of `TeamResponse` with required non-null `id` (UUID string) and `name` (string).

For an intentional contract update, start the current API from the repository root:

```powershell
dotnet run --project apps/api/src/SquadSync.Api --launch-profile local
```

In another terminal, from `apps/web`:

```powershell
pnpm api:refresh
# Review openapi/squadsync.json against the approved API change.
pnpm api:generate
pnpm api:check
```

Refresh fetches `/swagger/v1/swagger.json` explicitly; Swagger needs no database. Stop for owner review if the live contract differs from the approved endpoint. Commit the reviewed snapshot and generated types together. Generation and `api:check` read only the snapshot and reject external references. CI, tests, typecheck and build never refresh Swagger or need a running API/database.

The single setting `NEXT_PUBLIC_API_BASE_URL` defaults to `http://127.0.0.1:5050`. It is a public, build-time browser setting, never a place for secrets. To override it, set it in your terminal before refresh, dev or build, for example `$env:NEXT_PUBLIC_API_BASE_URL = "http://127.0.0.1:5050"`. Only HTTP loopback origins are accepted, without credentials, paths, query strings or fragments. Changing the API origin does not widen its CORS permission for the web origin `http://127.0.0.1:3000`.

`openapi-fetch` **0.17.0** uses generated `paths`, omits credentials and refuses redirects. Non-2xx responses throw `ApiError` with HTTP status; transport failures throw a useful local-API error with the original cause. Failed requests must not become empty collections. Mocked client tests cover successful and empty Team collections, HTTP/transport errors and local URL restrictions.

TanStack Query **5.105.3** owns remote data. The Server Component root layout imports the small Client Component `QueryProvider`, which maintains one cache per mounted provider. Generated types describe the contract; the client executes the typed HTTP operation; a feature query puts its result in that cache; a component reads query loading, error and data state. Keep transient UI state local and represent selected Team context in the route; avoid copying Team data into component state. Provider tests verify cache retention across renders and isolation between mounts.

Client Components under that provider can call `useTeams()` from `src/features/teams/use-teams.ts`. It returns the Query result, including `data`, `isPending`, `isError` and `error`, for the generated Team collection. Reads share `teamsQueryKey` (`["teams"]`) and remain fresh for 30 seconds; later mounts can reuse the cached collection. The query passes cancellation to the typed client, propagates request failures, and rejects a missing response body instead of substituting `[]`. A real empty collection remains a successful result. `TeamCollection` uses this Development-only all-Teams query solely for the workspace list; it does not represent authenticated account membership or ownership.

The selected route renders `TeamDetail`, which calls `useTeam(teamId)` using the generated `GET /api/teams/{id}` success type and the shared typed client. The URL supplies the identity; no collection lookup or local copy of Team state is needed. Fetching one resource avoids downloading and searching an unbounded list for each detail view. Keys `["teams", "detail", teamId]` isolate each Team's identity from other Teams and from the collection cache. The hook uses the same 30-second stale time, cancellation signal, and missing-body/error handling as existing read hooks. HTTP 404 means that resource was not found and offers return navigation; HTTP 500 and transport failures show an error with retry. Neither is a successful empty collection. Malformed route IDs are rejected before fetching. Focused fetch-mocked tests cover fresh detail mounts without list reads, ID switching/cache reuse, missing bodies, 404, server/transport failures, and keyboard retry/return controls. Workspace navigation only marks `/` as the current page.

`useCreateTeam()` uses `useMutation` because POST is an explicit write triggered by submission; `useQuery` reads remote state by cache key. The mutation uses generated request/201 response types and `apiClient.POST`, with automatic retries disabled to avoid repeating a write. Success invalidates the exact `teamsQueryKey`, so returning to the workspace refetches its previously fresh collection. `CreateTeamForm` keeps the name and feedback locally, trims whitespace and rejects blank input for immediate feedback; the API remains authoritative for validation and persistence. It locks submission synchronously, displays pending/error state, and uses `router.push` with the returned Team ID rather than guessing an ID or selecting by name. Cancel returns to the workspace. Creation does not assign ownership or link members.

## Source layout

### Add Player data boundary

`usePersonCandidates({ q, limit?, cursor? })` performs bounded `GET /api/people/candidates` reads through the shared client. It trims `q`, enables automatic fetching only for 2–100 characters and integer limits from 1–20, and defaults to 20. Query keys include the trimmed query, limit and opaque cursor; callers pass `nextCursor` back unchanged and reset the cursor when changing the search. Each result is a generated `{ items, nextCursor }` page with minimal candidate names and `personId`; no whole-directory filtering or identity verification occurs. Loading/error states and cancellation follow the existing read hooks.

`useAddPlayer(teamId)` accepts `AddPlayerInput`: exactly one non-null `personId` or `newPerson`, plus the generated roster fields. The narrow feature union compensates for Swagger's prose-only exclusivity rule; generated DTOs remain unchanged and the API validates business rules. `add-player-input.typecheck.ts` checks invalid combinations during `pnpm typecheck`.

The mutation sends one `POST /api/teams/{teamId}/roster/players` and returns the generated 201 roster entry. Success invalidates the exact target Team roster and membership keys, refetching mounted queries and their Overview totals; other Teams, Team identity, workspace list and candidate queries remain untouched. Automatic mutation retries are disabled even when the QueryClient defaults enable retries.

The typed `AddPlayerError.failure` distinguishes `validation` (400), `not-found` (404), `conflict` (409), and `unknown-outcome`. `problem` preserves server ProblemDetails/validation feedback when supplied. Unknown outcomes distinguish a `transport` failure from a missing/unreadable/unexpected server `response`; callers should check the roster before deliberately repeating a potentially committed write. The Add Player form retains inputs and requires a successful roster refresh before another submission after an unknown outcome.

The Team-scoped read hooks `useTeamMemberships(teamId)` and `useTeamRoster(teamId)` live beside `useTeams` under `src/features/teams/`. They use the same typed client, 30-second stale time, and Query result states. Their keys are `["teams", teamId, "memberships"]` and `["teams", teamId, "roster"]`: including `teamId` isolates each Team's cached data, while the final segment separates the collections. Switching IDs starts with pending data for an uncached Team instead of displaying the previous Team's collection; returning within the stale time reuses that Team's cache. The hooks pass the fetch abort signal so Query can cancel requests that no longer have observers.

TanStack Query owns these remote collections and their loading/error state; future components should keep only transient UI interactions locally. As with `useTeams`, successful `[]` means the API returned an empty collection. HTTP/network failures and missing bodies propagate as errors instead of being converted to `[]`. Fetch-mocked hook tests cover represented-person/role/status/jersey fields (including null jerseys), empty results, failures, Team switching, cache reuse, and cancellation. The hooks themselves own no presentation or write operations.

- `src/app/`: root route, layout, metadata, and Tailwind styling tokens.
- `src/app/query-provider.tsx`: Client Component providing TanStack Query to interactive descendants.
- `src/lib/api/`: generated schema, local base URL configuration and typed HTTP client.
- `openapi/` and `scripts/openapi.mjs`: committed contract and explicit refresh/generate/check workflow.
- `src/components/workspace-shell.tsx`: shared header, workspace navigation, main landmark, and footer. The small `workspace-navigation.tsx` Client Component reads the pathname for accurate `aria-current`. The single navigation item needs no mobile menu; it becomes a compact bar on narrow screens.
- `src/features/workspace/workspace-landing.tsx`: Server Component landing content with the interactive Team collection.
- `src/features/teams/team-collection.tsx`: workspace Team list, loading, empty and retry presentation.
- `src/features/teams/team-detail.tsx`: selected Team identity, loading, not-found and failure/retry boundary. Child content mounts only after the Team resolves; future Team pages can reuse this boundary.
- `src/features/teams/team-overview.tsx`: independent roster-entry and membership totals, loading, empty and retry presentation using the existing reads. These are collection lengths, not active-player counts or authenticated permissions.
- `src/features/teams/team-roster.tsx` and `team-roster.module.css`: query-state presentation and a semantic player list with labeled jersey/status details. `RosterList` maps generated API entries to rows keyed by roster-entry ID, preserving distinct same-name people and row identity when reordered. Jersey strings are displayed unchanged; null or absent values show Not assigned. The CSS Module stacks each row on phones and wraps long values; semantic headings, list structure and definition labels live in the component.
- `src/app/teams/[teamId]/roster/page.tsx`: roster deep link, ID validation and All Teams return path, reusing TeamDetail before mounting the roster read.
- `src/features/teams/team-route.ts` and `src/components/team-navigation.tsx`: shared ID validation and URL-derived contextual navigation inside the existing sidebar. Only implemented destinations are links.
- `src/app/teams/[teamId]/page.tsx`: route-backed Team context and return navigation.
- `src/features/teams/use-teams.ts`: typed Team collection query using the shared remote cache.
- `src/features/teams/use-team.ts`: typed Team detail query with an ID-specific cache key.
- `src/features/teams/use-create-team.ts`: typed Team mutation and collection invalidation.
- `src/features/teams/create-team-form.tsx` and `src/app/teams/new/page.tsx`: accessible name form and creation route.

The shell and workspace landing remain Server Components. Their Client Component descendants handle pathname and remote-query interaction. The Team page stays a Server Component to resolve and validate route params; TeamDetail and TeamOverview are Client Components because they use TanStack hooks. The root layout preserves the shell and QueryProvider cache across client navigation; page content changes with the route. No shared Team layout is required for this slice. The URL owns the selected ID so a deep link/reload works without a prior workspace visit or local selection state. The Roster page reuses TeamDetail with its own child content; Members can use the same boundary when delivered.

## Compatibility notes

Quality tools are pinned in `package.json` and the lockfile. ESLint **9.39.5** matches the peer ranges of the React, import and accessibility plugins shipped by `eslint-config-next` **16.4.3**. Although ESLint 9 is marked deprecated by the registry, ESLint 10 currently falls outside those plugin ranges; upgrade them together when compatible. Prettier **3.9.10**, Vitest **5.0.5**, jsdom **30.1.3**, and React Testing Library **16.3.3** were validated with the pinned runtime.

Tailwind CSS and `@tailwindcss/postcss` are pinned to **4.3.3**. Global CSS imports Tailwind with `@import "tailwindcss"` and defines styling tokens with `@theme`; source detection is automatic. The dedicated PostCSS plugin handles vendor prefixing, so a separate Autoprefixer dependency and Tailwind JavaScript configuration are unnecessary.

Use a checkout path without `#`, such as `D:\Utilities\Projects\Csharp\squadsync`. The previous Windows `C#` path caused a reproduced null-byte pathname error in Tailwind 4's stylesheet resolver. Identical worktree tests built successfully outside that path and failed again when `#` was present. The scaffold now uses Tailwind 4 from the `Csharp` checkout.

`next.config.ts` scopes Turbopack to this web app and disables automatic agent-rule generation so `next dev` preserves repository-owned `AGENTS.md` instructions.

## References

- [Web Foundation ADR](../../docs/adr/0007-web-foundation-architecture.md)
- [UX Notes](../../docs/product/ux-notes.md)
- [System Overview](../../docs/architecture/system-overview.md)
- [MVP Scope](../../docs/planning/mvp-scope.md)
- [Coding Standards](../../docs/agentic-workflow/workflow/coding-standards.md)
