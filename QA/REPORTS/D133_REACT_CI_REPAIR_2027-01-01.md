# D133A — React lifecycle and CI repair — 1 January 2027

Status: local source-bound repair accepted; new exact-SHA hosted CI follows
publication. This completes the CI prerequisite of D133, not the broader Teacher
read/attendance shared-conversation family. Sol High; Desktop sole owner.

## Observed failure

Published Academy25b7c6227b58a8024ffb886be79ba8da5a53fc76,
[run52113210207](https://github.com/AcademyDesk/AcademyDesk/actions/runs/52113210207):
ordinary job161140757023 passed3036 API tests and reported zero frontend dependency
vulnerabilities, then failed TypeScript/lint with4 errors and60 warnings.
Three diagnostics pointed to reading driver.current in render; one to synchronously
mirroring resolved learner selection into state inside an effect. Paired
job161140757369 failed at the private Core source-access prerequisite; its later
checks were skipped. This is a genuine CI failure, not a passed release gate.

## Repair

- Render the active operation from subscription-delivered state; keep the ref for
  event callbacks/cleanup only. No ref read decides rendered content.
- Derive automatic exact learner resolution from the current authorized roster.
  An explicit pick must belong to that same result object/query; a partial,
  unknown, duplicated or truncated result never auto-selects a learner.
- Remove the effect that copied this derived selection into state/parent state.
  Two client regressions verify current/foreign/stale result handling.
- Display each assistant turn once through an accessible live log, rather than
  repeating the last assistant reply as both a turn and visible status.
- The bounded runner accepts only the known d132-web/d133-web isolated exports,
  and verifies a successful current-source build proof before loading the model.
  It snapshots that proof and preserves the original D132 export/evidence.

No lint rule, assertion, role/tenant permission, domain service, API/SQL transaction,
Core prompt/schema, model weight, approval, receipt or resource limit was relaxed.
The provider, model and backend are the exact accepted D132 artifacts.

## Current validation

| Check | Result / evidence |
| --- | --- |
| Full web lint | 192 files;0 errors,60 existing warnings; .build-check/d133-eslint-summary.json |
| Affected client suite | 141 PASS, including22 attendance checks; d133-client.log |
| Isolated web export/static segments/TypeScript | PASS; source unchanged; d133-web-result.json |
| Actual cached4B/Core/Identity/API/SQL/React | 17 browser +9 native PASS; packet9bc577436fc641e2817a40e80f0f653c |
| Current disposable SQL | db6ffc92baa74363a7622e88f5584d60; exact one mark/notice/audit, unchanged ledger |
| Independent completion check | 9 interpreted requests/18 original completions; original schemas, prompts, budgets and literal fields verified |
| Retained backend proof | 869 API/test/harness files byte-unchanged; prior3036API/40intakeSQL/50original attendanceSQL retained, not rerun without a relevant change |
| Core | unchanged67c1ecacf827b9a4a7f994477375bdaa98ec82f2; prior853 focused tests retained |

The live packet used the same17 assertions: unknown learner, correction, negation,
optional note/explicit removal, bulk unavailable, cancellation, missing mark,
explicit class/time, prepared review reload, discarded real201 confirmation,
GET-only recovery, next intake, both themes/mobile and genuine Core downtime with
Manual access. Source/export/original seven-container inventory were preserved;
owned resources were cleaned. Raw synthetic outputs/credentials/evidence stay local.
An initial standalone tsc before Next generated its route globals reported missing
LayoutProps; the subsequent actual Next build/generated types and typecheck pass.

Mini full CI at67c1eca remains failed at the same76 original failure/error IDs:
13failed/2570passed/63errors/1skip, no new IDs. Those original archive/Windows input
requirements are not fabricated or waived. New Academy CI must be checked against
the repair commit; private-source credential remains an owner/Actions-admin task.

## Functional continuation and limits

Teacher reads and attendance still do NOT share one general conversational driver.
Continue [D134](../HANDOFF/D134_TEACHER_SHARED_CONTEXT_2027-01-01.md), using existing
scoped services. Existing attendance class options are filtered batch-name matches
ordered descending, not an authoritative next-class result. Existing roster
lookup requires a learner-name filter and returns only id/name. Do not present
these as a complete timetable/full roster or invent meeting links/identifiers.

Broader Teacher/Platform/domain connections, meaningful duplicate-name identity
choices, durable shared context, independent held-out outcome qualification and
original critical/device/staging/recovery/release gates remain open. The17 checks
are one bounded attendance outcome, not17 workflows or90% coverage. BUG-AI-0001
and six original critical chains OPEN; Mini/Plus/Pro unqualified, Ultra deferred.

No main merge, Azure, paid compute, external inference/downloads, training,
production data or model/tier/default promotion. Existing work/evidence preserved.
