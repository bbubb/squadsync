# MVP Scope

## Status

Active. This document is the current MVP implementation baseline.

## Purpose

This document defines the first shippable product slice for SquadSync. It keeps the project narrow enough to build while still demonstrating meaningful architecture, domain modeling, full-stack delivery, and future cloud/service integration.

## Product Statement

SquadSync is a soccer-focused team management and match-planning platform for coaches. The MVP helps a coach organize a team roster, track player profiles and availability, plan matches, build lineups, and prepare for future integration with a separate lineup assistance service.

## Primary User

The primary MVP user is a soccer coach or team manager responsible for:

- Maintaining a roster
- Understanding player roles and positions
- Planning match-day lineups
- Tracking availability
- Communicating lineup-related changes later through notification workflows

Players and parents may become future user types, but the first MVP centers on the coach workflow.

## Included in MVP

### Team and Roster Management

- Create and manage teams
- Add represented people to teams through `TeamMembership`; attach player-only roster details through `RosterEntry` when the membership has a Player role
- Support roster correction and removal without deleting the represented `Person` or shared `PlayerProfile`.
- Track jersey number and roster status on `RosterEntry`; track dominant foot on the person-level `PlayerProfile`, with preferred positions deferred until the soccer-position/formation/lineup vocabulary is defined (see the [current profile/roster contract](../architecture/domain-model.md#current-player-profile-and-roster-implementation-contract))
- Track match-specific player availability through `PlayerAvailability`

### Membership and Roles

- Represent team participation through `TeamMembership` records
- Sprint 13 target: one current membership per Person-Team pair, with independently assigned fixed Team roles (including zero roles); end-dated participation preserves previous records. See [ADR 0003 amendment](../adr/0003-use-explicit-membership-model.md#sprint-13-amendment--participation-and-role-assignments). The previous single-role implementation remains until the transition is delivered.
- Keep authorization simple for the MVP

Authentication/account identity is deferred and remains separate from represented `Person` people. `CoachProfile` and statistics models are also deferred. See the [domain model](../architecture/domain-model.md).

### Match Planning

- Create matches for a team
- Track opponent, date/time, location, and match status
- Track player availability for a match

### Lineup Planning

- Select a formation
- Create a manual lineup
- Assign players to lineup slots
- Store the lineup for a match
- Prepare a future integration point for lineup suggestions

### Soccer-Subber Integration Contract

- Define a request/response contract for an external lineup suggestion service
- Provide a mock or adapter boundary inside SquadSync
- Keep the core platform responsible for team, roster, match, and lineup data

### Event and Notification Readiness

- Identify key events such as `LineupCreated`, `LineupPublished`, and `PlayerAvailabilityChanged`
- Document future AWS eventing/notification architecture
- Avoid implementing complex cloud infrastructure before the core product slice is functional

## Deferred Until Later

The following areas are outside the first MVP and should be introduced only through future issues and ADRs:

- Cloud-hosted production deployment
- AWS EventBridge/SNS/SQS/Lambda notification pipelines
- Separate `soccer-subber` microservice deployment
- AI-generated lineup explanation summaries
- Auth provider integration
- Mobile-first player/parent experience
- Multi-team organization management

## Success Criteria for the MVP

The MVP is successful when a reviewer can see that the project has:

- A clean, professional repo structure
- A coherent domain model
- A working backend API
- A working frontend dashboard
- Team and roster management
- Match and lineup planning
- A credible external service boundary
- Documentation explaining key architecture decisions
- A clear AWS/cloud roadmap

## Scope Principle

When in doubt, choose the smallest soccer-specific implementation that proves the architectural idea and supports the coach workflow.
