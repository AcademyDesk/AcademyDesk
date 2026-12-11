# D115 — protected dependent enrollment execution

11 December 2026. Base `c55cba52acbfe91b34e07a6c3519340fc8c79bda`, branch `codex/penta-host-integration-20261030`. Desktop/Sol High implementation and native acceptance. No main merge, Azure, paid compute, production data or model/tier/default promotion.

## Completed behavior

A task plan can now create a batch through its existing explicit approval flow, derive the actual BatchId from the verified committed result, and prepare, approve and execute the dependent enrollment for an existing learner. The host reuses `EnrollmentMutationService` and its shared deterministic admission rules/lock inside the caller's linked Identity/domain transaction. It does not nest an independently committing enrollment workflow.

The new bearer-only/no-store routes are `tasks/conversations/{conversationId}/enrollments/{requestId}` with prepare, approve, execute, cancel and GET recovery. Preparation accepts only the visible conversation version and step, never browser domain fields or authority. The protected review binds the step revision, current actor/academy/security/module authority, canonical plan fields, exact verified dependency receipt identities and resolved admission date/status. Human-readable learner and batch names are resolved from authorized tenant data. Date defaults are frozen in the assessed admission before approval.

Mandatory audit and the actual enrollment row commit atomically with the encrypted success receipt. Missing/modified receipt, audit, underlying enrollment or dependency proof cannot become a claimed success. GET-only recovery returns the original receipt without another planner call or domain dispatch. A repeated approved execution returns the same result; a new operation cannot replay the completed step. Completed enrollment history is protected from model edits/cancellation. Active approvals freeze changes; cancelling pending enrollment permits correction while retaining the already saved batch.

Existing committed operation rows remain the result ledger; no duplicate unaudited result store or schema migration was introduced. The host exposes only a verified internal EnrollmentId result. `Penta:Tasks:EnrollmentCreationEnabled` independently requires all existing task/result/batch gates and Testing environment, and defaults off. No appsettings or model catalog execution flag was enabled. The generic unknown-operation response now refers to academy records rather than misleadingly referring only to batches.

## Current-source validation

| Check | Result |
| --- | --- |
| Fresh source-only API/tests and SQL harness builds | PASS; zero warnings/errors |
| Full combined API suite | **2879/2879 PASS**, zero failed/skipped |
| Affected task/batch/servicing subset | 138/138 PASS; included in the full total |
| New protected Identity/HTTP/disposable SQL enrollment packet | **45/45 PASS**, including5/5 task/Manual races |
| Existing result coordination packet, unchanged assertions | 21/21 PASS |
| Existing protected batch packet, unchanged assertions | 45/45 PASS, including5/5 protected/Manual races |
| CI/native PowerShell parsing and exact completion guard | PASS; genuine45 witness accepted, partial44 refused; old21/45 guards retained |
| Preservation/cleanup | Original seven containers preserved; only exact owned SQL/database/login/container removed, lease released; unrelated DTO byte-identical/excluded; Docker stopped after native testing |

Enrollment acceptance covers current actor/tenant/module/role revocation after approval; anonymous/Teacher/other actor/other tenant denial; browser ID injection, stale context/hash, mandatory prepare/approve/execute/GET audit failures and rollback; missing/tampered original and dependency proof; duplicate admission, foreign student and changed capacity; cancellation, expiry, completed-history protection and discarded-response recovery. Each of five mixed enrollment races requires exactly201/409, one enrollment/creation audit and no429. Current batch races require201/400. Invoice/payment rows remain unchanged.

These are **scripted planner** tests with an **existing synthetic learner**. They prove actual protected batch-to-enrollment commits, not new-student intake, natural-language reasoning, browser/device UI, all-role positive coverage or90% outcomes. Preview-only step preparation remains distinct from the new explicitly approved execution route. Earlier source passes are historical, not added to current totals.

## Source-bound private evidence

All three native packets use the same source-only API/harness, qualified SDK10.0.405/runtime10.0.16, private synthetic temporary storage outside Git, unchanged3GiB admission/512MiB safety/480second SQL bounds and cached owned2GiB SQL containers. No downloads or model inference. Actual SQL setup applied86 application and7 Identity migrations with scoped runtime credentials.

| Packet | SQL run |
| --- | --- |
| Enrollment `1f912f6aa670478e92bd6daadf77781d` | `d21ddf1ba7754d3c863d2e8668fe99bd` |
| Results `70cba68c0bf447d69c005426e1804ccb` | `da6d313553a34a698af6e65ad7f15192` |
| Batch `024519c664dc4b1f85482b3606e23e50` | `29a04b5764ed4537b75d31469c601bf5` |

- API SHA256 `c2927b6e91ae20df3b6dbef5977564e3d6012a012703922a68379e255ad876c9`.
- Harness SHA256 `1e6af6aa581d780dd4e4ce555d3d2e523dd5b59d11708f49bfbd6492c465919f`.
- Test assembly SHA256 `1b58a3c476764fb288a17452441ba51b2585ef88aac6a22ca320e37afc61d638`.
- Full-suite packet `5362a1c90e7e435eb6dccd08e1daffcb`: source/assembly hashes, exact runner and TRX in `.build-check/d115-full-5362a1c90e7e435eb6dccd08e1daffcb`. Bounded3GiB heap/3GiB admission/512MiB system safety/180second cap; all source hashes unchanged. Verify TRX counters before using this record.
- Native logs, source snapshots, compile inputs, runtime and before/after inventory manifests remain private in `.build-check/d115-native`; focused test/build files under `.build-check/d115-*`. No raw evidence, credentials, generated output or preserved local DTO is committed. Original D114 memory/collector failures remain unchanged historical failures.

## CI and remaining launch blockers

[Exact parent CI48753948521](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48753948521) ordinary job completed **SUCCESS**, including API/SQL/private-media/frontend/browser/container checks. Its required paired Core job failed private-source access. The combined workflow is not green. D115 publication requires its own exact-SHA CI, including the new45-check module; source wiring and local passes are not that CI result. Secure read-only `PENTA_SOURCE_READ_TOKEN` configuration remains an owner/authorized Actions-admin action. Never expose a token, reuse broad Git credentials or skip the job.

Next: student-intake dependency execution, bounded host-verified completion metadata in the versioned Mini task contract, premium chat/review/recovery UI and actual cached4B compound/unseen evaluation. The current model request still does not describe completed steps; host reducer correctness does not fix that missing conversational context by itself. Existing all-role/16-family/PENTA5/Brain, private-original, device/security/performance and staging/migration/restore/rollback gates remain. Six original critical chains and BUG-AI-0001 stay **OPEN**;90% unproven, Mini/Plus/Pro unqualified, Ultra deferred. No production release claim.

[Next: D116, Sol High](../HANDOFF/D116_STUDENT_CHAIN_AND_MODEL_CONTEXT_2026-12-11.md).
