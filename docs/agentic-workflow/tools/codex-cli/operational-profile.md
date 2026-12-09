# Codex CLI Operational Profile

## Purpose

This profile defines how Codex CLI operates in SquadSync.

It maps SquadSync's generic agentic workflow architecture into Codex-native concepts: rules, skills, hooks, subagents, and AGENTS.md.

## Operating Model

```text
Generic workflow layer -> Codex CLI profile -> issue-scoped implementation -> validation -> PR review
```

## Operating Rules

Follow the [execution policy](../../policy/project-policy.md#execution-policy) at dispatch. The Codex implementation process hands off a draft PR and never approves or merges its own work.

Codex CLI must:

- work from GitHub issues and repository docs
- read `AGENTS.md` before making changes
- keep each task scoped to one focused change
- preserve documented architecture boundaries
- update docs when behavior, architecture, or workflow changes
- run available validation gates before reporting completion
- document validation limitations honestly
- verify Git state and create or switch to the issue-scoped branch before editing any files; stop without edits if repository state or branch creation cannot be established
- commit and push the issue-scoped branch and open a draft PR after implementation and available validation unless a documented blocker prevents handoff
- stop instead of guessing when scope or architecture is unclear

Codex CLI must not:

- add unrequested product scope
- implement soccer-subber optimization logic inside SquadSync core
- add new service responsibilities without an ADR
- begin broad refactors outside issue scope
- invent new architecture without approval
- auto-merge its own work

## Sprint preparation and metadata-only tasks

The first Codex task for a new approved sprint is its combined preparation issue, as defined in the [main-thread workflow](../chatgpt-github/main-thread-workflow.md#sprint-planning-in-the-main-thread). Verify issue readiness, use authorized GitHub CLI access to organize the existing Project board, audit previous closure and docs, and reconcile authorized metadata. Read back the board state and record evidence in the issue and tracker.

An approved sprint preparation issue that includes Project reconciliation authorizes adding one missing option for that sprint to the existing `Sprint` field on the SquadSync Project. Confirm the board, field and approved sprint, and use the board's naming convention. `GREEN` identifies the approved active sprint. `PURPLE` identifies an owner-accepted completed sprint. During preparation, set the approved active sprint's option to `GREEN` and set the outgoing sprint's option to `PURPLE` once the tracker confirms owner acceptance of its closeout. These color transitions are part of sprint preparation. Leave options that already have the correct color as they are.

If the CLI has no direct option editor, use the [GitHub Projects GraphQL API](https://docs.github.com/en/graphql/reference/projects#updateprojectv2field) through the authorized CLI. Read the complete option list first. Preserve each existing option's ID, name, description and relative order, and preserve colors outside the authorized transitions. Preserve existing item assignments during option updates. Read back the options and existing assignments after any option update, then verify any intended assignment changes on the scoped items. Other changes to fields, options, views or permissions require separate owner approval. Preserve unrelated metadata and approved scope. Stop on access or readiness blockers.

For explicitly scoped metadata-only tasks, no branch or PR is needed when no repository files change. Report acceptance evidence in the issue for owner review and closure. If approved repository changes are required, use the normal branch, validation and draft PR workflow. The owner accepts preparation before other dispatch and closes the preparation issue.

## Windows Sandbox and Git

Use the normal workspace-write sandbox with on-request approvals. If routine Git metadata operations or authenticated Git transport are blocked by the Windows sandbox, use Codex's supported approval/escalation mechanism for the understood operation. Session-scoped approval for repeated related Git actions is acceptable when their purpose and scope are clear. Do not make persistent Git configuration changes, alter ACLs, add credential workarounds, or rely on manual host-shell execution as the normal workflow. Full Access is not a normal SquadSync setting.

## Generic-to-Codex Mapping

| Generic concept | Codex CLI expression |
|---|---|
| Root operating map | `AGENTS.md` |
| Project policy | `docs/agentic-workflow/policy/` and `rules/` |
| Task specification | GitHub issue and `docs/agentic-workflow/specs/agent-task-spec.md` |
| Workflow lifecycle | `docs/agentic-workflow/workflow/lifecycle.md` and `rules/workflow-rules.md` |
| Rules | `rules/` |
| Skills / task playbooks | `skills/` |
| Hooks / lifecycle automation points | `hooks/` |
| Subagents / specialized roles | `subagents/` |
| Stop conditions | `docs/agentic-workflow/workflow/stop-conditions.md` |
| PR contract | `pr-reporting.md` and `.github/PULL_REQUEST_TEMPLATE.md` |

## Branching

Follow `docs/agentic-workflow/workflow/branching-strategy.md`.

Use focused branch names such as:

```text
feature/backend-scaffold
fix/lineup-slot-validation
docs/finalize-phase-0-standards
```

## Testing

Follow `docs/agentic-workflow/workflow/testing-strategy.md`.

Behavior changes should normally define or update tests before or alongside implementation.

## Completion Standard

A Codex CLI implementation task is complete when (see the scoped metadata-only exception above):

- work began only after Git state was verified and the issue-scoped branch was active before file edits
- issue acceptance criteria are addressed
- relevant validation has been run or limitations documented
- tests are added/updated when behavior changes
- docs/ADRs are updated if needed
- scope drift has been avoided
- the branch is committed and pushed and a draft PR is open with a summary based on repo-visible facts

If a documented blocker prevents commit, push, or draft-PR creation, the implementation may be ready for review, but the task handoff is incomplete. Report the blocker and do not claim normal task completion.
