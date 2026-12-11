# D112 - protected batch operations from a conversation plan

11 December 2026. Base: `d202a0e24f2d0ee4329eb61d9b8c682c98e1b415`. Desktop/Sol High; existing integration worktree and feature branch. No main merge, Azure, paid resources, downloads, model inference or tier/default promotion.

## Delivered

- Strict typed batch projection rejects unknown authority fields, other tools/revisions, malformed references, unresolved dependencies, unsupported kinds, invalid bounds and unsafe meeting URLs. Optional fields retain their defaults.
- Five authenticated, no-store HTTP actions under `penta/chat/tasks/conversations/{conversationId}/batches/{requestId}`: POST prepare/approve/execute/cancel and GET recovery. They require `Identity.Bearer`, current stored actor/tenant/role/module authority, a protected task session and the independent Testing-only `Penta:Tasks:BatchCreationEnabled` switch.
- Preparation takes a visible expected conversation version and selected step, and reads the proposed details from the protected current plan; it never accepts a replacement domain payload in that preparation request. The host derives the internal plan revision when omitted and returns/binds the actual plan/step revisions, canonical fields and payload hash. An explicitly supplied stale plan revision still fails.
- Prepared -> Authorized -> Succeeded, with encrypted purpose/actor/tenant/session/version/status/expiry-bound state. Exact-field intent `ApproveBatchCreation` creates a scoped approval. Ordinary confirmation does not authorize execution.
- Shared BatchCreationService and the existing academy/admission lock order are reused. Batch save, protected outcome and mandatory completion audit commit in one SQL/Identity-enlisted host transaction. No parallel ERP implementation or model-side financial/permission rules.
- GET-only recovery after a discarded success returns the real batch/audit-backed receipt without another planner/domain dispatch. The same approved request is idempotent; another request cannot replay the bound plan. Expired approvals cannot execute, while a completed receipt remains recoverable during its owning session.
- Cancellation of unexecuted operations is durable and permits subsequent conversation corrections. While an operation is bound, new plan turns are conservatively blocked, including after success, until the result-aware coordinator is implemented. This prevents silent editing/re-execution of an approved or committed step.
- Case-insensitive Manual online/hybrid values now consistently require the existing mandatory meeting link. Existing optional-null defaults and business services remain.
- The existing ordinary GitHub CI SQL lane now runs `PentaBatchProtected` and requires its exact 45-check/five-race completion witness. Other release gates and the private paired-Core job remain intact.

## Current acceptance

| Check | Result |
| --- | --- |
| Current affected API tests |190/190 PASS; zero skipped |
| Existing production acceptance guards |15/15 PASS; original critical gates remain open |
| Source-only API/test build |0 warnings / 0 errors; fresh compilation |
| SQL harness build |0 warnings / 0 errors; same compiled API |
| Real Identity + protected TestServer HTTP + disposable SQL |45/45 PASS |
| Actual protected-execution versus Manual contention |5/5; exactly one201 and one400, one batch and one creation audit, no429 |
| Independent switch and environment gates |HTTP404 with batch disabled while task chat enabled; unit gates reject Development/Production even with switches set |
| Required execution/GET audit failures |503; unchanged batch/draft/receipt/audit snapshots |
| Role revoked after approval |Execute403 with no domain change |
| Receipt-access revocation |Current role/actor/tenant/module changes deny recovery |
| Context/plan/revision/hash/approval/step/tampered ciphertext |Refused without writes or planner calls |
| Missing/foreign references |Collection/refusal, no invented course/teacher/branch |
| Learner/enrollment/invoice/payment rows |Unchanged |
| Migrations/runtime permissions/cleanup |86 application /7 Identity migrations; scoped login; owned database/login/container removed |
| Resource preservation |Original seven IDs/images/stopped states preserved; validation lease released |
| CI wiring |PowerShell syntax and exact45-check/five-race witness extraction PASS locally |

The planner in these SQL tests is explicitly scripted. The HTTP/authentication, encryption, SQL, service mutations, approvals, audits, expiry, rollback and races are real. These results do NOT qualify actual model reasoning, browser usability, other portal roles or the90% target. No real4B inference was run in this batch. Earlier D105/D106/D109/D111 packets remain historical accepted evidence and were not substituted for these new outcomes.

Native packet `ca1efddb46434c2ead4eb681bf656592`; SQL run `8abb4ef5717042f3ad0b2287dcf082ff`. Private evidence includes actual source snapshots/hashes, compiler inputs, executed runner, build/test/TRX logs and SQL log under `.build-check/d112-native/ca1efddb46434c2ead4eb681bf656592`. Raw evidence and credentials are not published.

- API SHA256: `950580adb9933c097c0f1b1a38a69ce99a683d745687cf1b78b530e2d4ed404f`.
- Harness SHA256: `cfaf613751773b24c09ef018028933202542a87f832347fef4c26a003c08afa8`.
- Preserved local-only DTO SHA256: `79d014b24a5de14bde5e34697bc40d52752ff8f76ab9fdf982901ee10aacabdd`; excluded from the fresh QA compilation and absent at runtime.
- Twelve implementation/QA/test paths are byte-bound by the native witness. The additional CI-only wiring was separately parsed and its guard tested against that actual SQL log.

## Reproduction

Use the existing global validation lease, unchanged3GiB admission/512MiB safety RAM guards,480-second SQL cap, cached pinned SQL image and2GiB owned SQL limit. Preserve original containers; clean only exact run-owned resources. The local preserved DTO requires the explicit QA source-only import and fresh compilation. GitHub clean checkouts do not contain that unrelated local file.

```powershell
dotnet build tests/AcademyDesk.Api.Tests/AcademyDesk.Api.Tests.csproj --no-restore --no-incremental -p:UseSharedCompilation=false -m:1 -v:q -p:CustomBeforeMicrosoftCommonTargets=D:/AcademyDesk-penta-host/QA/tools/SqlHarness/SourceOnlyApi.targets -p:PentaQaSourceOnly=true -p:PentaQaCompileProof=D:/AcademyDesk-penta-host/.build-check/d112-api-inputs.txt -o .build-check/d112-bin
dotnet test tests/AcademyDesk.Api.Tests/AcademyDesk.Api.Tests.csproj --no-build --no-restore -o D:/AcademyDesk-penta-host/.build-check/d112-bin --filter 'FullyQualifiedName~PentaBatchCreationFieldsTests|FullyQualifiedName~PentaTask|FullyQualifiedName~BatchCreationServiceTests|FullyQualifiedName~BatchPreservationTests|FullyQualifiedName~BatchTimesTests|FullyQualifiedName~EnrollmentAdmissionTests'
dotnet build QA/tools/SqlHarness/SqlHarness.csproj --no-restore -p:BuildProjectReferences=false -p:UseSharedCompilation=false -m:1 -v:q -o .build-check/d112-bin
$env:QA_CLOUD_FINANCE_RECONCILIATION='1'
pwsh -NoProfile -File QA/tools/SqlHarness/Run-ReconciledPayment.ps1 -Module PentaBatchProtected -HarnessPath .build-check/d112-bin/SqlHarness.dll
```

Runtime route inventory grew from453 to458 routes; the five candidate routes remain default-off. Model-visible task catalogs still advertise execution_enabled=false and the batch binding stays draft-only until actual conversational/UI integration is accepted. No production feature configuration was changed.

## Retained failures and refinements

- Initial build: missing namespace import,2 errors; corrected without changing domain policy.
- Initial unit run:180 passed/2 failed because a JsonNode fixture was reused under another parent; corrected the fixture with DeepClone. The required online-link assertions were retained. Later182/189 passes are intermediate;190 is the final-source result.
- `f5a37d94515a423c8ebc28fb573f6f2f`: unchanged3GiB guard refused SQL startup. Freed authorized local cache/RAM; did not lower the guard.
- `821c0004e97744549bf0c3eca0722a9d`: new SQL fixture expected200 for an existing task-turn creation contract that returns201. Corrected the new fixture to the existing contract; retained the failure and owned cleanup.
- `c7ee9f0c5b9545c59fc6edb30a15c2e0` and `8f57ce5a0d9d46b1a6bddcb1fc42fe0b` passed45 checks on preceding source variants. The final packet above strengthens the independent switch gate and verifies host-derived plan revision with current190 API checks. No historical packet was rewritten.

## CI and remaining scope

Rechecked [D111 run48473604427](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48473604427): ordinary API/SQL/private-media/frontend/browser/container job PASS. Paired Core job FAIL at required private-source access; subsequent paired steps SKIPPED. Secure read-only Actions `PENTA_SOURCE_READ_TOKEN` remains an owner/authorized Actions-administrator action. No token was exposed or borrowed from connector credentials. The new commit needs its own exact-SHA CI observation.

Still required: result-aware conversation coordination and verified produced-ID dependencies; student -> batch -> enrollment; human-readable resolved approval labels and premium chat/review/recovery UI; actual4B compound/unseen prompts; positive all-role/16-family outcomes; existing browser/physical-device/security/performance/visual, private Core/archive CI, staging/migration/restore/rollback and release gates. Base task-class comments describe its draft-only methods; update that overview when the coordinator replaces the conservative freeze.

All six original critical issue chains and BUG-AI-0001 remain OPEN. Mini/Plus/Pro remain production-unqualified; Ultra deferred.90% is unproven. No main/Azure/production changes.

Next: [D113 result-aware task coordination](../HANDOFF/D113_RESULT_AWARE_TASK_COORDINATION_2026-12-11.md), Sol High.
