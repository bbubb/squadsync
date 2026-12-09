# Codex CLI PR Reporting

## Purpose

This document defines how Codex CLI should open and summarize a draft pull request for completed work.

For repository changes, after scoped implementation and available validation, Codex must push the issue-scoped branch and open a draft PR unless a documented stop condition prevents it. Failed, unavailable, or incomplete validation must be recorded honestly in the draft PR. Codex must not merge its own PR or close the related issue.

For explicitly scoped metadata-only tasks with no file changes, report acceptance evidence in the issue for owner review per the [operational profile](operational-profile.md#sprint-preparation-and-metadata-only-tasks); do not manufacture an empty PR.

## PR Summary Requirements

A Codex-generated PR should include:

- what changed
- why it changed
- related issue number
- files or areas changed
- acceptance criteria status
- validation performed
- validation limitations
- docs or ADR impact
- known limitations or remaining review risks
- known follow-ups

## Acceptance Criteria Mapping

Codex should map each issue acceptance criterion to a status:

```markdown
## Acceptance Criteria Status

- [x] Criterion 1 — completed by ...
- [x] Criterion 2 — completed by ...
- [ ] Criterion 3 — not completed because ...
```

## Architecture Notes

If the task touches architecture, service boundaries, workflow structure, dependencies, or project conventions, Codex should explain the trade-off and whether an ADR is needed.

If no architecture impact exists, write `N/A`.

## Known Limitations

State checks not run, incomplete criteria, temporary constraints, and remaining review risks explicitly. Write `None` only when none are known.

## Follow-up Work

Codex should suggest follow-up issues when it discovers related work outside the current scope.

Codex should not silently implement follow-up work unless the issue explicitly includes it.

## Review Tone

PR descriptions should be concise, factual, and understandable to a future reviewer.

Avoid vague claims such as "improved architecture" unless the PR explains exactly what changed.
