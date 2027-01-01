# D134A — protected Teacher read foundation — 1 January 2027

Status: backend foundation accepted locally, not yet connected to the Teacher
composer or Mini intent contract. Desktop sole owner; Sol High. Do not count this
as a completed shared conversational outcome or model qualification.

## Implemented on the existing host services

Versioned teacher-workspace-read.v1 projections, separately default-off under
Penta:TeacherWorkspaceReadsEnabled and the existing Testing-only attendance/pilot
policy. No new backend, migration, DI service or model authority was introduced.

- GET /api/teacher/penta/workspace/classes/upcoming: current actual class-session
 assignment, Scheduled status, starts in the server-clock half-open31-day window,
 earliest first,10rows plus hasMore. Server AsOfUtc/ThroughUtc make the scope clear.
 This is upcoming scheduled classes, not ongoing/history/all future classes.
 Empty results mean no matches in that window, not no classes forever.
- GET /api/teacher/penta/workspace/classes/{sessionId}/roster: current assignment,
 same-tenant batch, active enrollment, optional2–80-character learner filter;
 omitted filter gives10rows plus hasMore. Duplicate enrollments do not duplicate
 learners. These are bounded results, not an exhaustive roster when hasMore=true.
- Class fields: id/batchId/batchName/start/end/deliveryMode/appropriate room only.
 No meeting link is fabricated from batch defaults. Online rooms are withheld.
- Roster fields: id/name/nullableStudentNumber only. Equal full names can be
 distinguished by permitted record codes; future UI must display the exact record
 reference when codes are missing/nonunique, never guess another private attribute.
 No learner contact, medical, administrative or financial fields are projected.
- Both reads reuse TeacherAttendanceService current actor/profile/role/stamp,
 active academy/Teacher and serializable Identity/domain scope. Required read
 audits commit before a result is returned. Model claims/roles/tenant IDs cannot
 grant access; every later operation still rechecks its own authority.
- Existing strict attendance v1 option parsers, protected reviews/digests, old
 encrypted receipts, finance and Manual operations are unchanged.

## Current source-bound native validation

- API and SQL harness builds:0warnings/0errors, cached .NET10.0.16; no packages
 downloaded. Exact compile witness includes both new API files and excludes only
 the preserved unrelated untracked PentaAcademyReadContracts.cs draft.
- Full API suite:3036 PASS/0FAIL/0SKIP, current read API source unchanged.
 Private packet: .build-check/d134-tests-17a83fc113fe4eb4a0265ada624557cf.
- Real Identity/disposable SQL:25 new Teacher read checks PASS, original 40
 attendance interpretation/approval/recovery checks PASS unchanged. No scripted
 model reply is represented as model quality. No actual inference was run here.
- Native packet0bcccb4d4f8b4876a069993fa3d03476;
 SQL run2d652869ef354f8e87909a57eb944054;
 private read summary .build-check/d134-read-summary.json.
- API SHA2567486c8805b2664d82d6a4f944a961432ed6fc10c26cf5015afee9d890eebfb11.
 Harness SHA256cfd346bf2f6e4fe31146e80196d13410d0f672715f085faa7373899d7a633969.
- Checks cover anonymous/Admin/Student denials, claimed query authority ignored,
 current actual assignment despite a different default batch teacher, future
 window/status/order/UTC/limit, unfiltered/filtered/duplicate-name rosters,
 inactive enrollment and duplicate enrollment, foreign/unassigned/unknown class,
 corrupt cross-tenant batch references, malformed filters, default-off behaviour,
 mandatory-audit failures and current inactive/stamp/tenant/profile/role revocation.
 Attendance/notices/drafts/invoices/payments/enrollments are unchanged by reads.
- Existing CI module retains its40 assertions and additionally requires all25
 new read cases, including their summary. No test or release gate was weakened.
- First native run passed. Source snapshots, original seven stopped containers,
 all worktrees/evidence/weights and the unrelated local DTO remain preserved.
 Only this run's disposable SQL container/database/login were removed.

## CI and retained evidence

React repair70283c45 is published. Its run53092006918 passed3036 API then failed
3 frontend dev dependency audit findings; lint/downstream checks skipped.
Dependency repair30b016d4484123864314d4834568fe5d144c7455 is published;
[run53093038150](https://github.com/AcademyDesk/AcademyDesk/actions/runs/53093038150)
has passed the dependency audit and TypeScript/lint steps; ordinary SQL is
in progress, and paired Core is failed at its private-source prerequisite. Locally
360 audited / 0 vulnerabilities,192-file lint0 errors / 60 existing warnings and
web export/types PASS. A newer source publication
requires its own CI; do not call a previous run the current combined-source gate.

Unchanged Mini67c1ecacf827b9a4a7f994477375bdaa98ec82f2 retains its original853
focused test proof. D133A actual4B17 browser + 9 native / 18 completion checks retain their
original source/export, not relabelled as this read API or dependency lockfile.
Paired Core needs secure read-only PENTA_SOURCE_READ_TOKEN; original Mini archive/
Windows full-suite failures remain. No evidence/hashes were fabricated.

## Next exact integration

Continue D134B in the existing D134 handoff: one Teacher composer with bounded
read/attendance classification, selected current class/learner and actor/epoch
context. Use these host read projections, meaningful duplicate choices and fresh
checks; do not spoof v1 options or treat a roster as a selected learner.
Teach class/roster-read→attendance follow-ups, corrections/clarification/cancel,
accurate statuses and GET-only recovery before another write. Add current-source
client/API/Core plus actual cached4B browser acceptance for the combined outcome.
No broad all-role capability or90% coverage claim follows from this foundation.

BUG-AI-0001 and the six original critical chains remain OPEN. Independent held-out
qualification, all-role eligible outcomes, physical devices, restore/staging and
release gates remain. Mini/Plus/Pro unqualified; Ultra deferred. No main merge,
Azure deployment/paid compute, external inference, model downloads/training,
production data changes or model/tier/default promotion.
