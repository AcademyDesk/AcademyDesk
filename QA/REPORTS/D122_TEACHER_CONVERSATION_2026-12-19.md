# D122 — protected teacher creation in task conversation

Date: 19 December 2026. Desktop is the sole delivery owner. Academy base:
`b1182b467ca427270c4e5183ba6e883bb2fa8524`; Mini base:
`77ef657248ea3fb3b2edac97873ca2aadd37f131`. Publication identities and exact-SHA CI
are recorded separately after feature synchronization. No main merge or Azure.

## Implemented host and frontend

- Added credential-free teacher creation to the existing task conversation's
  prepare → explicit review/approve → execute → audited receipt/GET recovery flow.
  Current Identity/actor/tenant/module/tool authority is resolved independently.
  Serializable academy locking links Identity/domain transactions. Existing
  TeacherCreationService performs the real write; no new account/role service.
- Shared the existing guided teacher validation without changing Manual rules.
  Optional blanks are omitted; missing names require follow-up. Possible matches
  by name/email, including inactive teachers, are held for Manual review. No merge.
- Verified teacher receipt outputs supply TeacherId to a dependent batch. The
  batch still has its own review/approval/save. Completed parents cannot be edited
  or re-executed; mandatory audits and lost-reply GET recovery remain enforced.
- Scoped branch labels are frozen with exact reviewed IDs. Consent explicitly says
  this creates a teacher record without a login account; Manual /teachers remains.
- Fixed real bootstrap defect: chat previously required all three original intake
  operation tools before showing Plan & act. Strict negotiated subsets now allow
  any supported available operation, including teacher-only configurations.
- Added independent `Penta:Tasks:TeacherCreationEnabled`; all chained flags AND
  Testing environment are mandatory. No production activation or tier promotion.

This is a fourth *host connection* among nine currently catalogued writes, not
four of nine production-qualified conversational outcomes. Teacher live-model
acceptance is recorded below. Five host connections still remain: enrollment
update/transfer, class creation/reschedule and payment collection. The broader
all-role/16-family/PENTA-five/Brain backlog is larger than those five adapters.

## Current deterministic/native/UI validation

| Check | Result | Source-bound local artifact |
| --- | --- | --- |
| Source-only .NET API/tests and SQL harness builds | PASS, no warnings/errors | `.build-check/d122final-*-build.log`, compile proof |
| Full API suite | 2909/2909, zero failed/skipped | `.build-check/d122final-full-46dd1cafadf2435aa43d1cc32c0a7252/` |
| Real Identity/protected API/disposable SQL teacher suite | 40/40, includes five201/409 duplicate races, no429 | `.build-check/d122final-native/ef5c5c5af48c4151855f707d6308e97f/` |
| Task client/receipt/recovery/catalog subsets | 36/36 | `.build-check/d122-client-fixture-final.log` |
| Isolated production web build/types/static segments | PASS,90 aliases | `.build-check/d122b-web-result.json` |
| Affected web ESLint | PASS | final three changed application files |
| Teacher React/Chrome,320/768/1440 × Orbit/Prism | 6/6 | `.build-check/d122-teacher-browser/2026-12-19T06-26-08.489Z-16068/` |
| Retained intake React/Chrome on current export | 7/7 | `.build-check/d120-task-browser/2026-12-19T06-24-26.237Z-9124/` (legacy helper directory name, current run) |
| Workflow YAML/unique jobs/step IDs/PowerShell syntax | PASS | `.build-check/d122-ci-yaml.json`, `d122-ci-matcher.json` |
| New strict40/40/five-race CI matcher | actual log accepted once; five invalid summaries rejected | same matcher record |

Browser transport is intercepted invented data, not real SQL/model browser proof.
Screenshots show consent, readable branch, reachable review fields and both themes;
reload recovers by GET without another POST. Existing seven intake cases remain.
Real SQL covers current actor/tenant/role denial and revocation, foreign branch,
missing fields, stale/hash/intent substitution, required-audit rollback at prepare,
approve, save and recovery, tampering, cancellation, expiry and exact receipt binding.
Identity users/roles and student/enrollment/1000 invoice/600 Reconciled ledger are
unchanged. SQL run `f724af5bd98c47c68cac4fb9e55e31f3`,86 domain +7 Identity migrations;
owned database/login/container removed, original seven stopped containers retained.

Exact tested binaries (API source unchanged after final build):
- API SHA256 `e3b6703bd0d32d16d6457dde62f780a221b1110ec1ef7424ff88dedd603748ff`.
- Tests `fb0fa95fc9e5f5f8570645535a6c35f994503a9537ecf75350e0f26b7aac8b6f`.
- Harness `77e4f63c7b062efe2bcb4012ee3a6194608a7fd0b07cf9ed303169c0e386d76d`.
Workflow/helper-only validation after that build is separate from API verdicts.

## Failures retained, not converted to passes

- Initial SQL setup failed before product assertions because the explicit CLI
  allowlist missed --audit-task-teacher. Added the named argument, preserving the
  allowlist/ownership checks; failed packet1284a4f0 and later genuine passes retained.
- Initial teacher/batch-subset browser test exposed the actual bootstrap defect above.
  Failed packet `2026-12-19T06-20-28.750Z-22588` remains. Fixed app/strict subset tests,
  then rebuilt a fresh isolated export. Corrected a copied student sentence in the
  synthetic teacher fixture; final six-case run uses the corrected fixture.
- Review caught a malformed workflow insertion before publication. Rebuilt the
  eight-line bounded diff from HEAD; YAML, each PowerShell block and exact matcher
  validated. Original malformed bytes remain in earlier source-bound QA snapshots.
- Actual cached4B teacher packet `6dfcf29f835941ecaffe14aac7ee5a21` failed at the first
  check: correct teacher/batch tool routing, but invented surname Unknown, dates,
  meeting details and URL, and omitted the supplied course ID. No domain save.
- First prompt/reference candidate packet `029f44d49bc64890a2d27bad4e2aa7b5` also
  failed first check: an explicitly excluded enrollment was added; optional batch
  values invented and CourseId omitted. No domain save.
- Second prompt candidate `e1a9bbc4065d403abc3a6841b3c1833e` failed first check:
  teacher assignment expanded to a third goal and mapped to enrollment; structured
  completion failed. No domain save. Original prompts/completions/witness bytes
  remain private; no acceptance assertion, token limit or test question weakened.

## Core candidate and live acceptance

Mini candidate published on its existing feature branch at `40d1e07b4356f7d7b052377f7241166de27d7824`.
This is an incomplete qualification checkpoint, not activation or a release.

Candidate separates initial sparse extraction instructions from follow-up edits,
distinguishes structural JSON requirements from missing business data, explains
teacher assignment belongs within a new batch, and excludes negated effects.
Literal reference UUIDs additionally require supplied current-turn or typed-host
context; grammar-valid invented IDs alone are not accepted. Real host still checks
record/tenant/business authorization. This is not full scalar provenance or a
claim that a prompt makes the model reliable. Selected task/API/admission/outcome/
reply/inference suite:123/123 PASS, one existing Starlette deprecation warning;
`.build-check/d122-mini-linux/1350459732374d9b977751c62ca529fd/`.

Final teacher packet `ec7fede6fc344f11b625cbb52cf222bb`: **FAILED,3/5 checks
passed**. Correct two-operation routing, missing-surname follow-up, real approved
teacher save and GET-only receipt recovery passed. Dependent batch prepare failed
because the generated draft omitted the supplied CourseId while adding dates,
status, meeting link and other unrequested defaults. The batch was not saved;
final saved-status/Identity/finance comparison was UNRUN (the40-check SQL suite
independently covers those invariants). Two planner calls/five model completions.
This candidate improves the teacher path but is NOT accepted as a full compound
outcome. Do not activate/promote it or describe all AI work as complete.

Runtime source bundle
`ed1b5b109c97b7ab51529166708b36fda6956f712d8b66e68bd467d4434e8caf`;
Mini working source SHA256 for task_dialogue.py
`827500650562408a02004693b8c8d1e5bd66e9bfa45da2ece015c74191bda240`.
Raw source/completions/retained native witness/ACK remain private in that packet.
Owned SQL/model/Core containers/network removed, no cleanup errors; original7
containers, model weights, host/Core/web source and primary export unchanged.
No new model downloads, external inference or Azure. Source/model limits and all
five original acceptance checks were kept; a failed check stops the packet.

Current-source context packet `7fa563b9205a44959dc529a2a8729b5d` passed all seven
native application checks (five planner calls/15 completions), including current
in-flight tenant/role/module revocation, concurrent exact-person isolation,
GET-only history and unchanged domain/finance. **Overall wrapper FAILED** during
cleanup with a generic resource/inventory abort. The old catch did not retain the
underlying exception. Final sources/export/original7 inventory were unchanged
and cleanupErrors was empty. Code inspection exposed repeated SQL ownership
rediscovery racing the owned container's removal;10 focused tests reproduce and
protect that lifecycle boundary while rejecting unexpected/original changes.
The corrected guard remembers only the immutable ID returned by the existing
strict parent/label/image checker, retains RAM/VRAM/time/original-inventory checks
and now records monitor error details. Host/native assertions are unchanged.
Current guard suite65/65 PASS; CI explicitly includes the new10 checks.
Fresh bounded context retest result follows; the original failed envelope remains.

Final current-source context packet `348ca48fe1b046cea9c639da0f0f3359` also
**FAILED**:3/7 native checks passed (the same three revocations); concurrent
conversation check stopped on HTTP503, not a demonstrated cross-person leak.
The real native server logged `Unexpected empty grammar stack after accepting
piece: ? (30)` while processing the last structured completion. Core observed
HTTPStatusError and correctly refused completion. Five planner calls,15 generation
attempts (14 completions,one native HTTP error); later isolation/history/domain
assertions were UNRUN. Source bundle remains ed1b5b10. The first concurrent person
reply contained the correct distinct fields; the second failed at the provider.

Resource monitor/owned cleanup now completed without abort or monitor error;
original7 inventory, Core/host/web source and primary export unchanged, no cleanup
errors. Native witness SHA256
`36651c22c820f94e4be95757671926d6a5b27aa2d1814fb17c9f5fce3b566460`.
This verifies cleanup behavior, not successful overall AI acceptance. The earlier
7/7 application pass with a failed envelope and this later provider failure both
remain visible. No retry-until-green or claim that123 offline cases qualify native.

A second immediate blocker is now recorded: native JSON-schema grammar stability.
Preserve the failed payload/schema/source/runtime profile and private logs. Reproduce
at the native provider boundary, repair the schema/runtime integration, then rerun
the unchanged current/held-out packets. Do not bypass structured decoding, silently
retry, relax validation or swap to synthetic/external inference to hide the fault.

### Evidence-based next repair

First stabilize the native grammar boundary and preserve exact request/schema
witnesses. Do not keep adding examples until one question passes. Tool decomposition,
operation selection and scalar extraction are separate concerns: these native
failures demonstrate that valid JSON/tool selection does not prove grounded
field values. Next add bounded field-level source evidence/sparse extraction,
preserve explicitly supplied references, reject invented optional values and
ask a clear follow-up when evidence is missing. Review finite per-record
extraction rather than decoding every selected record and optional field at once.
Both Core and host must retain independent authority/current record validation;
never substitute a regex tool router, synthetic provider or larger model claim.
Test held-out learner/teacher/course/link/date/negation/multilingual prompts and
existing intake/history/revocation invariants before claiming the repair works.
Then connect the five remaining existing adapters; no backend rewrite.

## CI and release limits

D121 Academy exact b1182b46 [run50449609131](https://github.com/AcademyDesk/AcademyDesk/actions/runs/50449609131):
ordinary API/SQL/Blob/frontend/build/browser/container verification SUCCESS.
Separate paired Core job FAILED at private source credential; subsequent steps
skipped. Dedicated read-only Contents PENTA_SOURCE_READ_TOKEN still needs owner/
Actions-admin configuration; do not reuse broader credentials or skip the job.
Its historical pinned transport is not current model qualification.
Mini base77ef657 [run50449487644](https://github.com/AcademyDesk/PentaMini/actions/runs/50449487644)
FAILED:2292 passed,13 failed,63 errors,1 skipped,5 subtests. Original private review/
curriculum/template/Windows plan archives remain missing. Current selected123 is
not a replacement full-suite success. Phase1 observed-check input also remains
missing; no original archive/hash or validation receipt was fabricated.

Six original critical chains (BUG-DATA-0001/0002/0003/0010, BUG-SEC-0001,
BUG-AUTH-REVOCATION-001) and BUG-AI-0001 stay OPEN. All-role outcomes, prompt
injection/stale-context, mixed traffic/replicas/capacity, physical devices,
staging/migration upgrade/restore/rollback and release acceptance remain. Current
migrations in a disposable fresh database do not qualify production upgrade.
Mini/Plus/Pro unqualified; Ultra deferred.90% usage/100% permitted outcome coverage
remain unmeasured targets. Existing work/evidence/models/untracked DTO preserved;
no downloads, external inference, paid resources, main merge or Azure deployment.
**Sol High** remains appropriate for integration/security/semantic repairs.
