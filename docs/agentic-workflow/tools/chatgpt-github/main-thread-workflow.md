# Main Thread Workflow

## Purpose

The main ChatGPT thread acts as the project control room for SquadSync. It should maintain overall project coherence, inspect the repository when needed, plan upcoming work, and decide when to branch into focused sprint or issue discussions.

The main thread is not where detailed implementation work should happen. Implementation, debugging, and PR-specific review should usually happen in scoped branch threads.

## Responsibilities

Use the main thread for:

- roadmap and phase decisions
- guided reorientation and understanding checks at phase boundaries
- sprint planning
- deciding what issue should be worked next
- creating or refining GitHub issues
- reviewing sprint closeout summaries
- deciding whether follow-up issues or ADRs are needed
- checking whether a phase is complete enough to proceed
- keeping GitHub issues, GitHub Projects, docs, and PRs aligned

## Standard Main Thread Prompt

Use this canonical prompt when starting or re-orienting the main SquadSync planning discussion:

```text
We are working on SquadSync inside the ChatGPT Project “SquadSync.”

Use the GitHub connector for repository context and authorized GitHub actions when needed.

Repository:
https://github.com/bbubb/squadsync

Thread role:
Main planning thread / project control room

Goal:
Reconstruct the current project state from GitHub, explain the next planning decision, and preserve human ownership before bounded execution begins.

Required starting context:
- README.md
- AGENTS.md
- CONTRIBUTING.md
- docs/planning/project-roadmap.md
- docs/agentic-workflow/README.md
- docs/agentic-workflow/tools/chatgpt-github/README.md
- docs/agentic-workflow/tools/chatgpt-github/navigation.md
- relevant open GitHub issues, pull requests, and Project state
- additional source-of-truth documents selected through navigation.md for the current question

Instructions:
- Derive the current phase, sprint, and task state from GitHub; do not rely on prompt text or chat memory.
- Identify stale issues, conflicting documents, missing decisions, or unvalidated work before recommending execution.
- Explain the recommendation, why it is next, its risk, and the proposed next action.
- When the user requests reorientation or the project is at a phase boundary, provide a curated reading order, explain the relevant product, architecture, and workflow concepts in plain language, and ask focused questions that can expose misunderstandings before closeout or execution.
- Do not begin bounded sprint/issue execution or make unapproved repository changes until the intended state and action are confirmed.
```

This file owns the main-thread startup prompt. Other documents should link here instead of maintaining duplicate copies.

## Required Startup Behavior

On startup or re-orientation, the main thread should not jump directly into a branch-thread prompt unless an active sprint and issue have already been confirmed.

The main thread should first determine:

- current phase
- current sprint, if one is already active
- open issues and PRs
- completed setup or workflow tasks
- whether the next action is sprint planning, issue execution, PR review, or closeout

If the next phase/sprint has not been explicitly confirmed, the recommended next action should be to generate or confirm the sprint plan.

When reorientation is requested or a phase transition is being considered, the main thread should also identify what the human owner needs to review and understand. This is a deliberate checkpoint, not a requirement to turn every routine planning response into a tutorial.

## Main Thread Operating Loop

```text
1. Inspect repo/docs/issues/PRs as needed.
2. Summarize current project state.
3. Identify whether the next step is phase planning, sprint planning, issue execution, PR review, or closeout.
4. If a new sprint is next, generate a sprint plan and ask for confirmation before branch execution.
5. If the sprint is already confirmed, identify the next issue or PR to execute/review.
6. Generate or update GitHub issues as needed after human approval, including one Codex sprint-preparation issue for each new sprint.
7. After scope confirmation, provide the sprint-thread handoff. Dispatch the ready preparation issue first; review its evidence before other sprint work.
8. After branch work completes, review the closeout summary.
9. Update roadmap/issues/docs if needed.
10. Repeat.
```

## Startup Response Pattern

Use a structured project-state summary for **requested reorientation**, phase boundaries, or consequential uncertainty. Include current phase/sprint, relevant issues or PRs, next recommendation and any genuine owner decision. Provide a curated reading order or understanding check only when needed to resolve a material misunderstanding or architecture choice; do not quiz by default.

For routine ad hoc questions, design discussion or issue follow-ups, answer the actual question directly and make the smallest justified handoff. Do not turn the full reorientation outline into a mandatory response template. Confirm sprint scope and issue readiness at the existing planning gates below; routine explanations do not imply implementation approval.

## Sprint Planning in the Main Thread

Sprint planning belongs in the main thread.

For each sprint, the main thread should define:

- phase
- sprint name
- sprint goal
- scope
- included issues
- non-goals
- exact source-of-truth document and ADR paths
- expected branch/thread prompts
- acceptance criteria
- validation expectations
- project board field suggestions

The main thread may create GitHub issues directly when the scope is clear and the human owner has approved the sprint plan or issue creation.

After the sprint plan and issue scope are approved, create one combined sprint-preparation issue as the first Codex task in the sprint thread. Codex uses authorized GitHub CLI access to organize and verify the existing Project board, audit prior sprint closure and relevant documentation, and reconcile approved issue metadata and readiness. Include the tracker and scoped issues, use the board's existing fields and reflect dependencies in readiness. When Project reconciliation is in scope, Codex may add the approved sprint as a missing option in the existing `Sprint` field and apply the active and completed sprint colors defined in the [Codex operational profile](../codex-cli/operational-profile.md#sprint-preparation-and-metadata-only-tasks). Record read-back evidence or an access blocker in the preparation issue and sprint tracker. Review and accept this preparation before dispatching product or pilot work.

Creating an agent-task issue is a drafting step. Before adding or retaining `agent-ready`, compare the completed issue with the current repository paths, source documents, architecture decisions, acceptance criteria, validation, and stop conditions. If an existing label is stale, surface it for correction before handoff.

## Branch Thread Handoff

When a sprint or issue is ready for execution, the main thread should use the [Standard Branch Thread Prompt](branch-thread-workflow.md#standard-branch-thread-prompt) and populate:

- repository
- current issue/PR/sprint
- goal
- scope
- exact task-specific source paths
- non-goals
- acceptance criteria
- validation steps
- instructions to inspect the issue/docs first

A branch-thread handoff should happen only after the sprint/issue scope is confirmed.

By default, generate a sprint-level branch-thread prompt. Generate an issue-level branch-thread prompt only when the task needs isolated execution, review, or debugging.

## Sprint Closeout

When a branch thread finishes its scoped execution, bring a closeout candidate summary back to the main thread. The main thread should then recommend whether to:

- mark the issue complete
- create follow-up issues
- update docs or ADRs
- adjust the roadmap
- proceed to the next sprint

Present closeout evidence, limitations, unresolved questions, and any required reorientation to the human owner. Do not declare a sprint or phase closed solely from an agent summary; closure requires the applicable issue/PR state and human confirmation.

## Human Checkpoints

The human owner should be asked for confirmation before:

- starting a new sprint
- closing a sprint or phase, or declaring a phase transition ready
- changing phase direction
- adding a new architectural pattern
- creating a large batch of issues
- changing scope
- merging work that has not been validated

The human owner should not need to manually manage every implementation detail once the sprint and issue scope are approved.
