# D121 — production readiness, CI correction and task admission

Desktop / Sol High. Academy base `73656d2cb9471eb9669ea9af4834e833425c6072`,
existing `codex/penta-host-integration-20261030`; Mini base
`d8904905ec445d68729fcd85b2d4a9408f42862b`, existing
`codex/academy-conversation-core-20261123`. Continue the accepted program, not a
new audit. No main merge, Azure, paid resources, downloads, production data,
training or model/tier/default promotion.

Published Mini candidate:
[`77ef657248ea3fb3b2edac97873ca2aadd37f131`](https://github.com/AcademyDesk/PentaMini/commit/77ef657248ea3fb3b2edac97873ca2aadd37f131).
Its API bytes match the accepted live packet; this publication is not activation.

## Readiness answer

**Development/acceptance candidate; NOT production-ready.** Significant existing
backend, Manual and host-security work is retained. The remaining work includes
functional conversational coverage and qualification, not only visual polish.
There is no defensible overall readiness percentage or measured 90% score yet.
Count distinct eligible business outcomes and roles, not API tests or declarations.

| Area | Completed evidence retained | Remaining acceptance / connection |
| --- | --- | --- |
| Backend and domain integrity | D120 current 2895 API tests; 52 batch SQL + 40 full intake-chain SQL checks, ten included races; many earlier bounded finance/role/media repairs | Original critical chains and exact release-source/native/device/staging gates |
| Compound AI intake | Student → batch → enrollment, missing-detail/correction/review/save/receipt recovery; historical D117/D118 real cached4B + protected SQL/browser; D120 current names and native chain | Broader prompts, roles, actions and eligible-outcome coverage; do not treat historical model tests as new D121 results |
| AI/Manual visuals | Orbit/Aura and Prism foundation; D120 seven current responsive task-browser cases and build/type/lint evidence | All-screen/role/device acceptance; a shell or Manual link does not establish conversational completion |
| Other portal capabilities | Existing bounded Platform, Teacher and Student/Guardian paths and domain services are preserved | Free-prompt, authorized end-to-end acceptance across all four portals / 16 existing families |
| PENTA five / models | Executor has connected bounded functionality; cached4B is under local evaluation | Pulse/Navigator/Twin/Autopilot/Brain scope and actual outcomes; Mini/Plus/Pro unqualified, Ultra deferred |
| Release | Existing guarded workflow, source/evidence history and preparation remain | Exact successful required CI, original private inputs, critical/device/staging/restore/migration/rollback/capacity acceptance |

Concrete current-source parity gap: `PentaTaskCatalog.Keys` describes **nine**
planning operations, but `PentaTaskConversations.CatalogAsync.operationTools`
exposes only **three** protected compound-chat saves (student intake, batch create,
enrollment create). The six additional connections are teacher create, enrollment
update/transfer, class create/reschedule and payment collection. Existing protected
services/guided adapters should be reused; do not rewrite the backend or count
planning descriptors as completed outcomes. This nine-operation catalog is not
the denominator for the entire 16-family product.

## Exact D120 CI failure and correction

[50232902399](https://github.com/AcademyDesk/AcademyDesk/actions/runs/50232902399)
finished with both jobs failed. Ordinary verification passed restore/API tests,
dependency audit/type/lint and SQL modules through the actual **52/52** batch
packet, then its obsolete workflow matcher required **45/45**. Later SQL modules,
Blob/frontend/build/container checks were unrun in this failed CI attempt.
This is a missed CI expectation update, not evidence that the passing SQL packet
failed a product assertion. `.github/workflows/verify.yml` now requires the exact
52/52 summary, five races and scripted-planner qualification, exactly once.

The actual retained D120 native log passes that matcher. Five negative cases
(old count, wrong total, incomplete races, duplicate summary, missing summary)
are rejected. Private witness `.build-check/d121-ci-matcher.json` records the
checks. No minimum-count wildcard, ignored error or weakened assertion.

The separate paired job still fails private source access. A dedicated read-only
Contents `PENTA_SOURCE_READ_TOKEN` is an owner/Actions-admin configuration blocker;
no broad credential reuse, secret printing or required-job skip. A new published
SHA requires its own observed CI result.

## New local context packet and diagnosed availability defect

Extended the existing native fixture without replacing its original 19-case
baseline. The new seven-case packet adds actual-model in-flight tenant/role/module
revocation, two concurrent distinct-person plans, GET-only independent history,
malformed caller authority refusal and unchanged domain/finance checks.

First packet `41387c6e02964672ac11e4bd0aa0e0f6`, SQL
`cd37becf57d643e28e6540ffec60aa30`, FAILED at concurrent interpretation: expected
201, actual503. The first three in-flight revocation checks passed; later checks
were unrun. Original native bytes were retained, fsynced and SHA256-acknowledged
before exact owned cleanup; original seven containers and all source/export bytes
were preserved. Core logged `PoolTimeout`; one concurrent Core request returned
503 while the other returned200. No evidence established person-data mixing.

Source diagnosis: each task plan performs several separately leased completions.
The current plan can reacquire the model lease for its next stage before the
other request wakes, exhausting the other's unchanged30-second wait. This is Core
scheduling/admission, not a demonstrated model-weight or teacher-routing defect.

Mini `academy_tasks_api.py` now admits complete task interpretations FIFO: one
running plan and two waiting requests per event loop. Admission remains inside
the existing115-second overall deadline. Overflow fails safely; queued cancellation
and deadline release capacity. No prompts, records, authority or results are stored
in the queue, and empty event-loop state is removed. Native lease ownership,
unknown-outcome quarantine, wait limit, output/schema/context budgets and host
permissions remain unchanged. A cancelled HTTP request cannot release its running
native inference worker; combined API/provider tests prove that boundary.

Selected offline Linux tests: **120/120 PASS** (existing113 + seven admission/API
cases), one existing Starlette deprecation warning. Includes FIFO/overflow,
queued cancellation/deadline, exception/loop cleanup, actual ASGI request binding
and cancellation while native work remains leased. Evidence
`.build-check/d121-mini-linux/3d4e54d529324c83821eec2b5b40c69a/`; first unit-wrapper
attempt `a1efb6a4abd24da4b82d2145563e206d` retained a source-witness injection error
after pytest exit0; corrected source-bound rerun is the accepted result.

Live retest **7/7 PASS**, five actual planner calls / **15 completions** with no
completion failure. Same seven cases, prompts, budgets and guards; no relaxed
concurrent-success assertion. Packet `e48b24b1c11c470bb86d71042eefd75d`, SQL
`13b711cf2e474b0fbc5f55dacd685de6`, source bundle
`a351ff9aad8657f469ff59c80b06b2c19b64b4a95bac5a6008ad8cba39fa338d`.
The native witness was retained/fsynced/SHA256-acknowledged before exact owned
cleanup. All86 domain +7 Identity migrations, scoped runtime SQL login, unchanged
domain/reconciled-ledger state, original seven containers, source and export
integrity and no cleanup errors verified. Evidence:
`.build-check/d121-task-context/e48b24b1c11c470bb86d71042eefd75d/`.
Witness SHA256 `7875d5d265563b54e9370f21d4094a0c58a6c20729943f816ce7274858a1ba60`;
API `c9721d2b7752558ceb6d97a61a548da32bc167ce6b1f50d7069c6d8a0034e992`;
harness `e36da1ecedc4ecfd3629c12336207408200ddbf683b7e42e1b33d28cece00e5a`.
The malformed caller-authority case verifies no state mutation or model dispatch;
normal host authentication still performs its required authoritative reads.

Single-process task admission does not qualify mixed query/task traffic, replicas,
all-role semantics or large-school capacity. Natural-language prompt injection
still needs separate acceptance; malformed JSON refusal is not equivalent proof.

## Current verification and next work

- Native harness source-only build: zero warnings/errors. App source unchanged;
  rebuilt API informational version binds base73656d2c, so its binary hash differs
  from the retained D120 binary. No new2895/full-browser verdict is claimed here.
- Current production-guard/task-client tests: **42/42 PASS**; strict CI matcher
  positive + five negative cases PASS. No new frontend or Manual application edit.
- Original untracked DTO/evidence/model/worktrees preserved. Bounded local cached4B
  testing uses original admission/resource/time guards and exact owned cleanup.
- Six original critical records plus BUG-AI-0001 remain OPEN. Missing original
  Mini archives and legacy Phase1 `observed-checks.json` remain genuine private
  input blockers; no fabricated replacements or broad audit restart.

Execution path: finish this packet/CI observation; connect the six existing
planning/adaptor gaps with actual approvals/results; continue all-role/16-family/
PENTA-five eligible outcomes and model qualification; complete original critical,
device, staging, restore/migration/rollback/capacity gates before an explicitly
authorized Azure release. **Sol High** next for these domain/security connections.
