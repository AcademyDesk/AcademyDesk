# D118 — guardian intake, rejected preparation and cancellation

Publication resumed17December2026 after interruption. Accepted results below were
produced13December and retained with their original source/witness hashes; they
are not new17December test runs. Mini publication d8904905ec445d68729fcd85b2d4a9408f42862b
includes runtime d509469 and a documentation-only successor. Both feature tips
were fetched and unchanged at resume. Unrelated work remains preserved.
All retained host/web/Core source hashes were compared with current files on
17December and still match; accepted tests were not repeated.

Exact Mini publication CI
[49076077507](https://github.com/AcademyDesk/PentaMini/actions/runs/49076077507)
FAILED:2285 passed,13 failed,63 errors,1 skipped,1 warning,5 passing subtests.
Failures include missing original private follow-up review/curriculum/runtime-source
archive inputs. The selected113 tests do not replace this full-suite requirement;
no assertions were weakened or missing receipts recreated.

13 December 2026. Desktop / Sol High. Academy base
`c7d24b376b3349abb5c417d43bd079d62f0ab1cd`, existing feature branch
`codex/penta-host-integration-20261030`. Continue the accepted D117 adult intake
outcome; no audit restart, main merge, Azure, external/paid inference, customer
data, model training or model/tier/default promotion.

## Defects and changes

**Rejected preparation poisoned reload.** The client persisted a fresh operation
pointer before POST prepare. On a definitive 400/409/422 rejection, no operation
existed, but reload attempted to GET that nonexistent operation and entered unknown
state, blocking recovery of the saved parent. Three new controlled client checks
reproduced this on the D117 client. The client now removes only that fresh rejected
pointer. Unknown replies, server failures and existing prepared/approved/succeeded
operations retain recovery. No approval/authorization or backend rule changes.

**New learner was misrouted as enrollment.** Real held-out wording, “admit new
learner” with DOB/student number, produced three correct extracted goals but the
route stage selected enrollment, batch, enrollment. The old route instruction
explicitly said “An enrollment CREATE admits a student”; the routing stage also
lacked the host field/reference/output structure needed to distinguish creating
a person from creating a placement link. Argument generation exhausted its
unchanged 768-token bound, and the host rejected the ERROR turn before any write.

Mini candidate `16b3d538225598212f8a36c0caafad1dda5d1623` corrects that ambiguous
instruction and supplies host catalog entity/field/reference/output metadata to
the model's routing stage. It still makes a real model classification per goal;
no keyword routing, reply repair, fallback write, automatic retry or larger model.
Only current host-permitted tools can be selected. No model-supplied authority,
new tools, IDs or domain operations. Existing contracts and 256/192/768 decode
bounds, 8192 context, temperature 0 and cached 4B weights stay unchanged.

**Intake attributes were expanded into unrequested effects.** That candidate
passed the initial compound routing and12 browser cases, then a new single-intake
request in a separate conversation was decomposed into two student creations and
an unrequested enrollment. The unchanged bound rejected it; no second intake was
saved. Candidate `dbdd84cab30c70102dfe35a54343de254240bdb0` adds contrasting goal
guidance: guardian/contact/DOB fields belong to the same intake, and placement is
not implied by registering a person. The same frozen test prompts are retained.
The transparent QA-only witness now also records each actual model-call input,
privately, to inspect fresh-conversation isolation rather than speculate about
history contamination. Application/model production logging is unchanged.

The second candidate's private input witness proved `current: []`, but the model
still decomposed the singleton into learner plus guardian goals; its unsupported
reply was correctly rejected by the strict singleton acceptance. Packet
`0a2740f6102b4eeba99cfe068c685590` failed after12 observed cases, no final native
acceptance. This demonstrates a decomposition/field-ownership gap, not supplied
history contamination. Final runtime candidate
`d509469dcfeaaf4ef3cb861a9a0429cffd79a4cd` supplies host field ownership to goal
extraction (entity and field names only, no tool aliases/authority/record values)
and contrasting singleton/compound examples. Tool selection remains a separate
real model step. No test prompt, assertion, token/resource bound or guard changed.

## Evidence and current checks

| Evidence | Result |
| --- | --- |
| Controlled fresh prepare rejection reload checks | RED on old client for400/409/422; private `d118-client-red.log` retained. |
| Updated client suite | **19/19 PASS**, original14 retained plus3 rejection/reload cases, server failure preservation and approved-execution rejection recovery. |
| Mini model-free Linux task/API/outcome/reply/inference subset | Route candidate112/112 PASS (`f15956cf733e484b948251162cd38b84`); goal candidate113/113 PASS (`d6c47bb7e8b04946adb7173854942c4e`); final field-ownership candidate **113/113 PASS** (`631f39223c8e42a1ab9444416ed43542`). Network none, no model loading/downloads. One existing Starlette deprecation warning. |
| Updated guarded SQL harness build | PASS, zero warnings/errors. |
| Frontend production build / TypeScript / affected ESLint | PASS; existing Next16.4.5,90 static segments, isolated loopback QA flags. |
| Initial guarded model packet `ccf04e7a03ee4f918304ce3d0d490e11` | Refused immediately before loading at unchanged5GiB RAM guard; no model verdict. Original inventory retained. |
| Real held-out packet `b2e7202e7c3146bd9438452587f9924b` | FAIL at initial prompt, before domain writes: correct3 goals, wrong first route, completion_length rejection. Remaining cases unrun; original evidence retained. |
| Route candidate packet `edbd3f6ba2f34af2816a9e6fecbf2ab5` | Correct route;12 browser cases observed before the separate single-intake goal error. Overall FAIL; final native checks unrun, original inventory/source/export retained and cleanup errors0. |
| Final field-ownership actual-model integrated retest | **PASS:15/15 browser +16/16 independent native checks**,14 actual completions, packet `7fae8f9ce4f34703a8cbb0d4eed63b81`, SQL run `0d0ba06d0ce946ee8c9818d1f16c7bac`. |

Accepted run:13 December2026,11:43:26–11:47:35 IST. Runtime Mini source is exactly
d509469dcfeaaf4ef3cb861a9a0429cffd79a4cd; later documentation-only successors
do not change its source. Original seven-container inventory, Mini/host source,
205-file web source and662-file export hashes stayed unchanged; cleanup errors0.
All86 application and7 Identity migrations applied. Native witness bytes were
retained/fsynced and SHA256-acknowledged before database/login/owned-container
cleanup. Actual fresh singleton input had `current: []` and produced one
`create learner intake` goal; no previous task plan was supplied.

Retained evidence SHA256:

- Browser result: `1e736564af7f4cd17c07773281995d66fc3bfabf3759816418228e4aa223ec40`
- Native witness: `e42b70a7e446a328a22c3741aa89331bf9666a92ce1b448ea0393cf7aaa0982c`
- Web source manifest(JSON): `4e8a5c52ea8e09346a2ecf220f0c234bb231b9c7bc79e920974f1c9b8986b9b5`
- Export manifest(JSON): `dafdd5a8e34dee27e9ee575f8fc64f884cb466504ce99e6c66e06b83bc4db6dd`
- Core task_dialogue.py: `9b5465701d31e6e7aa35a04ad60cd5c97cd40f5610302a873c3e003df7c02d89`

The initial harness-only build omitted the dependency API DLL in its output. Exact
previously accepted D117 dependency binaries were copied into the isolated D118
output; no application API source change or misleading API-rebuild claim. The
API remains SHA256
`f0ff361e5dec47982cfdbf3c8029dce4de4e08c14bd566b5a1d4ad2b53c6c287`.
New harness SHA256
`c9927a42fcbe082ca97c5ff8a477a631fc66584ca25599b526617e867d6b5820`.
The unrelated passive untracked DTO remains excluded/preserved; prior source-only
compile proof remains applicable to the unchanged API binary. Current API/tests
are unchanged: D1172895 API and40 SQL/5races are accepted prior evidence, not rerun
counts. Exact c7d24b37 ordinary CI has now passed all API/SQL/dependency/frontend/
private-Blob/browser/container steps in
[49071194084](https://github.com/AcademyDesk/AcademyDesk/actions/runs/49071194084).
Its required paired Core job still fails at missing PENTA_SOURCE_READ_TOKEN.

## Live scenario and independent verification

The separate `penta-task-guardian-*` tools preserve the accepted D117 driver.
They use actual cached 4B/Core, actual React login/chat, current Identity/domain
services and disposable SQL. No token injection, API fixtures, response interception
or repaired model replies. Model questions are allowed to fail.

Passed checks: compound minor intake with missing parent details; conversational
guardian follow-up; exact review/approval/save without accounts; real course choice;
duplicate batch rejection after parent save; GET-only recovery after rejection;
unfinished correction; explicit cancellation after approval; cancelled-operation
reload; protection of saved work from broad chat cancellation; separate conversation
without prior draft/context; possible duplicate learner409/reload; unsaved draft
cancellation. Native verification independently checks actual learner/guardian/link,
minor permissions, exact row counts/audits/encrypted statuses, absent batch and
enrollment effects, unchanged Identity user count and finance fingerprint.

Actual native checks verify one minor, one new guardian/link with reviewed Mother
relationship and required access, no invented optional contact, exactly one
creation audit/successful student operation, exactly one batch preparation,
approval and cancellation audit, four original batches unchanged, no new batch or
enrollment completion, twelve original enrollments, six Identity users and exact
unchanged invoice/reconciled-payment fingerprint. This is partial-work preservation,
not rollback of a previously committed parent and not permission to delete it.

Both inspected D118 screenshots render Prism/light: the first artifact's historical
`guardian-partial-dark.png` name is misleading and retained unchanged. No new D118
dark-mode matrix pass is claimed; D117's true dark/light proof remains separate.
Batch review currently exposes the course UUID after recovery rather than its
readable lookup label; track that review-label improvement before owner acceptance.
These do not change the15 behavioral checks or native verdict. The UI is not
claimed completely polished. No screenshot bytes were renamed/recreated.

The fixture accepts only the separate `guardian-cancel` case in explicit Testing
task mode and validates current parent ownership/loopback/time limits. Retained
native witness bytes must be fsynced and SHA256-acknowledged before SQL cleanup.
Private host credentials and Identity keys remain outside Core's mount; all raw
synthetic evidence stays private. The original seven stopped containers, unrelated
local changes, models and QA evidence are preserved. Only exact owned resources
may be removed. Clean cache/working sets and the idle build compiler were released;
no document or system protection service was closed and no resource guard lowered.

## Remaining acceptance

One extended intake slice is not all-role/16-family/PENTA5/Brain or90% qualification.
Mini/Plus/Pro remain unqualified; Ultra deferred. Testing-only/default-off gates and
catalog execution flags remain unchanged. BUG-AI-0001 and the original six critical
chains remain OPEN. Continue real-model revocation/audit/concurrent-context,
held-out outcomes, physical-device/private-input/CI/staging, migration/restore/
rollback and capacity gates. Missing private archived Mini inputs remain genuine
blockers; do not fabricate originals or weaken full-suite assertions.
Broad chat cancellation after saved work remains deliberately refused with guidance;
the passing cancellation cases cover individual pending approval and an unsaved
draft. A future cancel-all-pending task graph must preserve completed receipts and
requires separate implementation/acceptance. Next:Desktop/Sol High,D119, with
review-label/true-theme follow-up also tracked.
