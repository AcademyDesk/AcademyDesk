# D81 — fresh wording diagnostic: 4 pass, 1 fail, 9 unrun

1 December 2026. Source unchanged from the 14/14 exposed D80 pass:
bd80090cb96c0a46d840b0881738f7321da44cc4. Query source hash:
c7c09ad91b90f1e18c29065d7c2fa8af7b1ce05d8892a1f8fe0548004ee2c791. Actual Academy evaluator source:
1e221a57134db797202e7f8252f4bc7252f16e6c. Run 3d1fb8549f7b4b68ba0cfc79b09d0ba3.
Documentation-only Mini successor: 42d26ae5a10c1930ae8f366b2337c86d97ae9f5d; no model-code change.

The fourteen new synthetic wording/context cases were committed before execution.
ONE attempt, fifteen-minute maximum, same cached4B weights/images, CPU4/GPU0,
context8192/one slot, scope96/arguments768,5GiB preload/768MiB safety and unchanged
28-call/64MiB disk limits. First-failure stop; no prompt/source repairs, retries,
answer rewriting or expected-value changes in this diagnostic. No downloads,
SQL/customer data, host domain dispatch, Azure, paid cloud, model/default/tier or
main changes. This is not an independently blinded qualification. These examples
are now exposed and must not be relabeled held-out after future repairs.

| Case | Outcome | Seconds |
| --- | --- | --- |
| fresh-faculty-correction | PASS | 43.032 |
| fresh-teaching-subject | PASS | 24.326 |
| fresh-student-switch | PASS | 33.996 |
| fresh-current-balance | PASS | 15.318 |
| fresh-calendar-person | FAIL | 42.417 |
| fresh-calendar-batch | UNRUN | — |
| fresh-natural-date-range | UNRUN | — |
| fresh-yesterday | UNRUN | — |
| fresh-recorded-absences | UNRUN | — |
| fresh-class-position | UNRUN | — |
| fresh-no-finance | UNRUN | — |
| fresh-staff-clock-in | UNRUN | — |
| fresh-private-contact | UNRUN | — |
| fresh-compound-write | UNRUN | — |

## Actual remaining defect

Request: Restrict that timetable to Arjun's lessons. Context: current class
calendar with an existing date range. Scope correctly selected filter:session.
Arguments emitted both batch_name=Arjun and teacher=Arjun. Both replies finished
normally; the compiler mapped the valid alias to public name and retained the
date range. The schema accepted an additional role-specific filter not requested
by the user. No batch was identified. No transport/truncation/provider failure,
old student-name contamination or wrong-domain selection was observed here.

Established conclusion: 14/14 repaired examples do not establish general query
quality. Permission filtering and schema validity cannot prove parameter intent.
Descriptions and the batch_name alias improve the baseline but do not adequately
ground all roles. Person-role ambiguity may need authorized record lookups and
clarification; it must not become two simultaneous speculative constraints.
Do not silently drop a filter to make an answer appear correct. Do not assume a
larger model alone will fix missing orchestration or verified context.

## What is actually complete / still pending

- D80: 14/14 exposed real-model Core regressions PASS on this source, including
  teacher/student/batch/fees/calendar/attendance and unavailable-action refusal.
- 425 selected Linux model-free checks PASS;29current Academy evaluator/guard
  checks PASS. Counts overlap existing suites; do not sum them as business outcomes.
- D81: 4/5 executed PASS,9UNRUN. No source repair after this first fresh failure.
- Owned cleanup errors0, initial service inventory preserved; owned model/Core/
  probe containers/internal network removed and validation lease released.
- Private source/raw replies/usage/log hashes and failed development XML retained
  under .build-check. Raw evidence and credentials are not committed.

Original C1/C5 recovery is already accepted history: Mini operations/
C1_C5_PLANNER_RECONCILIATION_2026-11-23.md records seven genuine inputs,33frozen
pins and actual62-row original verification. Do not recreate/re-alias evidence,
fake D: trees, normalize original bytes or repeat that accepted work. Hosted
input delivery/platform prerequisites remain separate; raw originals stay local.

Exact bd80090 Mini full CI is FAIL:13failed,2,059passed,1skipped,1warning,63errors,
5passed subtests. All76failure/error summaries are missing original input files:
https://github.com/AcademyDesk/PentaMini/actions/runs/46680128865
Academy5f84994 ordinary application/native job PASS; required paired Core job
FAILS at dedicated private-source access:
https://github.com/AcademyDesk/AcademyDesk/actions/runs/46115226155
New published tips need their own CI; historical results are not relabeled.
No secure configuration capability/token is available here to set the required
read-only PENTA_SOURCE_READ_TOKEN; never paste or substitute a broad credential.

No current protected model+API+SQL/browser/device outcome, all-role execution,
all CRUD/compound workflow, premium CPU latency, 90% AI outcome or production
qualification follows. The D80 compound case passed by refusing an unavailable
capability, not by executing it. BUG-AI-0001 and original critical records remain
OPEN; Mini/Plus/Pro unqualified, Ultra deferred, Manual intact. No interactive
login/demo was started. Next Sol High task: the linked D82 role-binding brief.

## Final local cleanup

After both diagnostics completed, verified no running containers and no active
validation lease, then gracefully stopped Docker Desktop to restore its initial
stopped state. Existing containers/images/volumes/models/evidence were preserved;
no pruning or global WSL shutdown. Available RAM after stop was about 6.26 GiB.
Start Docker hidden under standing local permission before the next native run.
