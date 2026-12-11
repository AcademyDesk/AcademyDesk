# D116 — conversational student intake, batch and enrollment

11 December 2026. Desktop/Sol High. Academy base
`0b00a4e0ce098f8ec5452e0689e312fc31aa852e`, existing feature branch
`codex/penta-host-integration-20261030`. Mini final contract/decoding repair published at
`2cd6c304ab57c68edef46bd8464ebfc99e8697a5` (initial contract647bab1) on
`codex/academy-conversation-core-20261123`. No main merge, Azure, paid inference,
production data changes or model/tier/default promotion.

## Completed behavior

- New student → new batch → enrollment is connected to the protected task graph
  and prompt-first PENTA chat. Missing details are requested conversationally;
  optional adult fields remain optional, minors require guardian details.
- Intake reuses StudentOnboardingService and shared validation inside the existing
  linked Identity/domain serializable transaction. Each action separately needs
  current host authority, exact-details review, explicit approval and save.
  Credential/account provisioning is deliberately excluded from conversational intake.
- The result ledger accepts only committed student/batch/enrollment domain rows
  plus the original attributed mandatory audit and encrypted receipt. Dependent
  enrollment identities come from those results, never browser/model-invented IDs.
- Completed parents remain saved if a later action fails, is cancelled or expires.
  This is three separately approved transactions, not an all-or-nothing transaction.
- Optional bounded `academy-task-outcomes.v1` supplies verified completion observations
  to Core without produced domain IDs, roles or tenant authority. Exact response
  acknowledgement is required. Completed steps and their dependency ancestors
  cannot be edited; unfinished steps can be corrected. Legacy requests remain valid.
- Scoped course/branch/teacher reference lookup uses current host permission and
  mandatory audit, bounded to20 choices. The selected reference is still validated
  at review and execution; lookup never grants permission.
- Premium central chat/right review panel, readable reference names, exact-details
  checkbox, truthful saved receipts/Manual links and light/dark responsive layouts.
  Mobile/tablet uses an inline review; desktop keeps the composer visible while
  the transcript scrolls. Pending operation expiry preserves saved parent pointers.
- Client snapshots bearer/epoch; session change invalidates work. Session storage
  holds only scoped UUID recovery pointers, not personal fields/prompts/approval
  secrets. Unknown responses latch recovery; GET-only recovery/reload never
  redispatches a prompt or save. Double submissions and plan edits during pending
  review are blocked. Ask academy remains the existing separate read mode.

## Current source checks

| Check | Result |
| --- | --- |
| Source-only API/test and harness builds | PASS, zero warnings/errors |
| Full combined API suite | **2895/2895 PASS**, zero failed/skipped |
| Initial affected subset |151/151 PASS before3 added context-header cases; all included in full2895 |
| Protected new-student chain, real Identity/HTTP/disposable SQL | **40/40 PASS**, including5/5 intake-versus-Manual races |
| Existing protected enrollment compatibility | **45/45 PASS**, including5/5 task-versus-Manual races |
| Existing verified-result compatibility | **21/21 PASS** |
| Existing protected batch compatibility | **45/45 PASS**, including5/5 protected-versus-Manual races |
| Client recovery/state tests | **14/14 PASS** |
| Production frontend build, TypeScript and affected ESLint | PASS;90 static segments; actual Next16.4.5 |
| Native Chromium task UI | **7/7 PASS**:320/768/1440px × light/dark plus lost-response recovery |
| Existing shared shell browser matrix | **36/36 PASS**:6roles ×3widths ×2themes |
| Mini selected Linux task/API/inference contracts | **111/111 PASS** |
| Mini portable Windows subset |81 PASS,1 intentionally deselected Linux-lock/API fixture; not full-suite qualification |
| Actual cached4B compound/follow-up/status smoke | **3/3 PASS**,6 real completions; interpretation only, no domain dispatch |
| PowerShell/Python/Node parsing and CI exact40 guard | PASS; genuine40 accepted, partial39 refused |

The SQL packet includes missing DOB follow-up, optional adult/minor guardian intake,
credential injection, anonymous/teacher/other actor/other tenant denial, current
revocation after approval, required-audit rollback at prepare/approve/execute/GET,
possible duplicates, cancellation, expiry, tampered receipt/missing proof, saved
history recovery and bounded outcome context. Five mixed races require one success
(task201 or preserved Manual200) and400, exactly one student/creation audit, no429.
Invoices/payments remain unchanged.86 application and7 Identity migrations applied
on disposable SQL. Domain/Identity services and assertions are not replaced.

These evidence classes are deliberately distinct: SQL uses a scripted planner;
browser tests intercept invented transport; any real-model smoke proves only the
recorded interpretation cases. Together they do not claim an actual-model-to-live-
SQL browser end-to-end pass or unseen conversational/90% production qualification.

## Private source-bound evidence

All raw packets remain local and uncommitted under `.build-check`; no fabricated
or reconstructed originals. Current API SHA256
`6d58f910f9eda082d2df331d7474da5778aa668039cb136302de06787fca6fb7`;
harness `4e91392ac88a05164ac594bc176398ed747a9a7cdd536db58ab9502b1f63f024`;
test assembly `6edcd88025b75f1c9c5b13a0401dc888e7f64df74c91e0e33f227178fc935d23`.

- Full suite: `d116-full-10181dacd0ad48179d9972540f3eb525`, exact TRX/source hashes.
- Final student chain: `d116-native/1174c358b60e41b9a675ca0b16e9a3a6`, SQL
  run recorded in result.json. Earlier96d829a120fe413db211e1f886ded80e40-pass
  snapshot retained; final packet adds the bounded actual host request witness.
- Enrollment: `d116-native/e2e288b020ab4f9c890f738c6f494180`.
- Result compatibility: `d116-native/cad37d5bdd114a6f829ce74e4f84c6f3`.
- Batch compatibility: `d116-native/3132d48fb6a644c6aeafc3f2afc8637c`.
- Final browser: `d116-task-browser/2026-12-11T14-53-42.135Z-19924`.
- Shared shell: `penta-workspace-shell/2026-12-11T14-54-23.556Z-19216`.
- Final Mini Linux: `d116-mini-linux/4f872de61718440db38cb07e526c5d6c`. Earlier100/109/110/111 snapshots retained, not additive counts.
- Actual4B: `d116-model/d9064e41d2e34951a023d9da79647246`;6 raw synthetic completions, source/entry/probe/request/weight/profile hashes and owned cleanup retained. Tested filesystem source hashes match the published Mini2cd6c30 runtime files; the packet records647bab1 as its then-HEAD base plus exact new source bytes.

Retained earlier failures:151 subset first had150PASS/1FAIL after a wording
change; the response now preserves upcoming field names and unchanged assertions
pass. Browser harness first lacked reload/ready waits; retained failures and added
waits for hydrated, enabled controls, leaving review/save assertions intact.
Linux cached image lacked pytest then its py.py shim; pure cached Python test
packages were mounted read-only, no global/package/model changes. Windows fcntl
collection is unsupported and recorded honestly. Results335989ce... and batch
a3a35ec2... were blocked before SQL start by3GiB admission; modeld7baa671... and
2a78a1cf... were blocked before loading by5GiB admission. No guards weakened.

Native uses qualified D:SDK10.0.405/runtime10.0.16, private TEMP outside Git,
3GiB admission/512MiB safety/480second SQL windows and3GiB heap/180second full
suite. Original7 containers and unrelated local DTO/evidence/models retained.
Only exact labelled/name-bound owned containers/database/login are removed.

## Reproduce / operational boundary

Use the qualified D: SDK/caches/private TEMP manifest described in D115. Build
`QA/tools/SqlHarness` with the current source-only API, then run:

```powershell
pwsh -NoProfile -File QA/tools/SqlHarness/Run-ReconciledPayment.ps1 -Module PentaStudentChain -HarnessPath .build-check/d116-bin/SqlHarness.dll
```

Use the current rebuilt harness, not an old default output. The existing runner
also accepts `-HarnessPath .build-check/d116-bin/SqlHarness.dll` for this packet.
For intercepted actual UI: production build `apps/web`, then
`node QA/tools/penta-task-conversation-browser.cjs`. Set `QA_BROWSER_EXECUTABLE`
to installed Chromium. Fixtures never supply production authority.

A live isolated task demo must explicitly configure Testing environment and all
`Penta:Enabled`, `Penta:Tasks:Enabled`, `BatchCreationEnabled`,
`ResultCoordinationEnabled`, `StudentCreationEnabled`, `EnrollmentCreationEnabled`
and `OutcomeContextEnabled` beneath `Penta:Tasks`, plus the bounded loopback Core
`Penta:Tasks:BaseUrl`. Core requires `PENTA_ACADEMY_TASKS_ENABLED=1` and current
source. Existing actual Identity credentials stay in secure local configuration,
never source. Login as an authorized academy Owner/Admin and select Plan & act
only when the host reports all three operation tools. Ask for student/batch/
enrollment, answer missing details, review each exact action, approve, save,
reload and verify original receipts; Manual opens the actual records. Existing
InteractiveDemo does not yet enable these new task flags; do not mislabel its
legacy/query behavior as this integrated demo.

The new operations remain independent Testing-only/default-off candidates.
Catalog execution flags remain false, unavailable roles/tiers remain unavailable;
existing read/Manual fallbacks are retained. No production switch was enabled.

## CI and next acceptance

Existing ordinary CI now enforces the exact40/5race completion marker and executes
the new browser packet. The frontend runner discovers the14client tests. Parent
Academy0b00a4e0 ordinary CI48792703319 SUCCESS; required private Core job FAIL.
Mini initial647bab1 full CI [48808220303](https://github.com/AcademyDesk/PentaMini/actions/runs/48808220303) FAILED:2272PASS,13FAIL,63ERROR,1SKIP,5subtests. Missing original archive/review/fixture inputs occur among these failures; no gate/assertion was skipped. Final2cd6c30 [CI48813946334](https://github.com/AcademyDesk/PentaMini/actions/runs/48813946334) was observed in progress before Academy publication; not a pass claim.
Read-only `PENTA_SOURCE_READ_TOKEN` needs the owner/authorized Actions admin; no
credential is available locally and the job is not skipped. Existing Mini private
original-archive/full-suite gates are unchanged.

All six original critical records and BUG-AI-0001 remain OPEN. Current all-role
16family/PENTA5/Brain, unseen compound/model+SQL+browser, physical-device,
performance, private-input/CI, staging/backup/restore/rollback and release gates
remain.90% is unproven; Mini/Plus/Pro production-unqualified, Ultra deferred.
Next: D117 actual integrated conversational acceptance and remaining adapters,
using the existing task/outcome/domain services without restarting the audit.
Continue Sol High for real-model/security integration; Sol Medium for later
routine visual polish. Publish feature branches only.

## Actual-model diagnosis and repaired final smoke

The first real packetdd510424da714eb78371a6385f20793e stopped after the goal
stage generated96 tokens and Core returned503. The goal schema can contain five
explicit effects; its previous96-token budget was insufficient for this detailed
three-effect prompt. Goal extraction now has256tokens, routing192, arguments768;
actual rendered-template fit, response limits, normal-stop validation, lease and
115second per-interpretation deadline remain. No automatic retry/truncation.

The next packetsa2a5159ff7f34436a28602645e5eae58 and witnessed
ea7cb210b5964d6fae7620ad3c170382 completed routing but failed strict validation.
The raw invented-data witness showed `${step-1.outputs.StudentId}` inside a
literal reference field, with no actual binding. Canonical UUID-only reference
grammar, exact selected source-slot/output alternatives and an explicit binding
example now prevent that invalid structure. No reply was repaired into a request.

Packet83a57259008340078b9e6e26b5a570ab passed initial3effect creation but treated
an unfinished draft correction plus preservation constraint as two new domain
updates. Packet98769803b85d473b8180d4d379a2aa80 then misused the unrelated goal-
overflow field for a follow-up. The current-plan classifier now has the actual
host state-machine choices: read/followup/status/cancel/clarify, no replacement
write/goals/overflow. A separate validator enforces the same restrictions even
if a provider ignores its grammar. Completed/unfinished observations reach this
phase. New DIFFERENT records require a separate plan/clarification, not silent
replacement of a saved or pending task.

Packet3fa41842f8734cf586f94816d1510d66 passed both operational cases but routed
current-plan progress as an outside-record read. The phase prompt now distinguishes
plan progress from external academy-record retrieval. Final packet
**d9064e41d2e34951a023d9da79647246 passed all3 cases with6 real completions**:
exact requested student fields/new batch fields, no invented optional fields,
dependent StudentId/BatchId bindings, only the requested unfinished batch-name edit,
and status with no plan/write. These are orchestration/grammar/context defects
exposed by actual4B testing, not evidence that a larger model was required.

Transparent QA entry captures exact invented completions privately without
changing returned values or model permissions. Production logs contain only
closed rejection reason/class, never prompts/replies/records. Model weights,
8192context, temperature0, native75profile and host authority unchanged; no model/
tier/default promotion. Fixed cached weights SHA256
`00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4`.
5GiB RAM/3750MiB VRAM admission,768MiB RAM/128MiB VRAM safety,4GiB model/256MiB
Core memory,900second fresh packets, private internal network and exact owned
cleanup retained. Original7containers/source/evidence unchanged. Docker logging-
driver startup failure90892e33... and all preloading RAM blocks retained too.

This3case result does not establish unseen prompts, complete AI capability coverage
or production qualification. Real model+protectedSQL+browser acceptance remains.
