# D111 — shared batch creation and native SQL acceptance

## Result and product scope

- [x] Manual batch creation now calls `Infrastructure/BatchCreationService.cs`.
- [x] Shared create and Manual update reuse the same field/reference validation and apply rules.
- [x] SQL create requires a caller-owned transaction, holds academy then admission locks through validation/save/audit, and never commits the caller's transaction.
- [x] Manual administrator and platform-owner creates explicitly use the mandatory atomic save/audit boundary.
- [x] Existing SQL unique batch-name constraint now returns a domain400 instead of duplicate-key500. Batch-code duplicate message remains unchanged. Update excludes its own row.
- [x] Existing request/response DTOs, optional-null fields, defaults, tenant references and update safeguards retained.
- [ ] A protected PENTA batch prepare/approve/execute/recover adapter and task-step binding are still required. This internal domain service is not an exposed tool and grants no authority.

No execution flag was enabled. All nine task descriptors remain disabled; batch remains draft-only. No new model inference, UI acceptance, positive all-role coverage or90% outcome claim belongs to this packet.

## Current-source checks

| Check | Result |
| --- | --- |
| Affected API tests, final source |70/70 PASS,0 skipped |
| Real protected TestServer HTTP/Identity + disposable SQL |22/22 PASS |
| Mixed Manual/internal-service duplicate-code contention |5/5: exactly201/400, one stored batch and one audit, no429 |
| Fresh source-only API/harness build |0 warnings,0 errors |
| Harness-only final fixture repair build |0 warnings,0 errors; API hash unchanged |
| Runtime local-only DTO absence |PASS |
| Learner/enrollment/invoice/payment snapshots |Unchanged |
| Migrations/runtime privileges/owned cleanup |86 application/7 Identity; scoped runtime login; database/login/owned container removed |
| Original containers |All seven IDs/images/stopped states unchanged; no new containers left |
| Global validation lease |Released |

The22 checks include absent transaction refusal; anonymous/teacher/cross-tenant denials; foreign course/teacher/branch references; optional-null creation and exact actor audit; code/name duplicate refusal; caller rollback; Manual/shared/platform audit failures; platform cross-academy creation; five contention pairs; unchanged learner/enrollment/financial rows. Direct service calls are controlled domain tests, not AI authorization tests.

Final native packet `6f5a0165640240ddb3f0994ab2cae609`; SQL run `2c482695153443e591f06901e017e4fc`. Private source snapshots, hashes, compiler witness, exact runner, build logs, TRX and SQL log remain under `.build-check/d111-native/6f5a0165640240ddb3f0994ab2cae609`. Raw evidence is not published.

- API SHA256: `a33b318d63ce57baddf0c6abc9551c4efb0a86af00e13e4a92c9b20cdaf48bdb`.
- Harness SHA256: `388bcb7a7b17c0ddae087e2172afb3b2ef10a5ebc4b1b12b19ce4171cb4f677d`.
- Base commit: `3183b49cc09faff9ebaf0b2257c480506ba36e90`; final six implementation/test paths are byte-bound in the private result.
- Preserved untracked DTO SHA256: `79d014b24a5de14bde5e34697bc40d52752ff8f76ab9fdf982901ee10aacabdd`.

## Reproduction

Stage/review only the intended source files. Preserve all unrelated local work. Use the existing validation lease,3GiB admission/512MiB safety guard,480-second SQL cap, cached image,2GiB owned SQL limit and exact ownership cleanup. Do not prune other containers. Build with the explicit QA import and **force fresh compilation**:

```powershell
dotnet build QA/tools/SqlHarness/SqlHarness.csproj --no-restore --no-incremental -p:UseSharedCompilation=false -m:1 -v:q -p:CustomBeforeMicrosoftCommonTargets=D:/AcademyDesk-penta-host/QA/tools/SqlHarness/SourceOnlyApi.targets -p:PentaQaSourceOnly=true -p:PentaQaCompileProof=D:/AcademyDesk-penta-host/.build-check/d111-tests/api-compile-items.txt -o .build-check/d111-harness
$env:QA_CLOUD_FINANCE_RECONCILIATION='1'
pwsh -NoProfile -File QA/tools/SqlHarness/Run-ReconciledPayment.ps1 -Module BatchCreationShared -HarnessPath .build-check/d111-harness/SqlHarness.dll
```

Final affected tests use the same already-compiled source-only API, without rebuilding its project reference:

```powershell
dotnet test tests/AcademyDesk.Api.Tests/AcademyDesk.Api.Tests.csproj --no-restore -p:BuildProjectReferences=false -p:UseSharedCompilation=false -m:1 -o D:/AcademyDesk-penta-host/.build-check/d111-harness --filter 'FullyQualifiedName~BatchTimesTests|FullyQualifiedName~BatchPreservationTests|FullyQualifiedName~BatchCreationServiceTests|FullyQualifiedName~EnrollmentAdmissionTests'
```

## Retained failures and repairs

All failed runs remain FAILED; no assertions were weakened or console results reconstructed. Private packets:

- `8004de972c294f6e972b2774289b1919`: Windows PowerShell script execution policy prevented startup; used the already-installed PowerShell7 runtime, without changing machine policy.
- `3cf3798f6446460ca656fa76c9dab431`: foreign-academy course absent in the base fixture; explicitly seeded synthetic foreign course/teacher/branch records.
- `504167a6305242b9afad4be38d510183`: runtime source check caught an incremental API artifact containing the preserved local DTO despite an excluded-input witness. Forced fresh source-only compilation; runtime type check retained. An input list alone is not assembly provenance.
- `d8edacf274454a9c993ffb7a6993dca8`: existing unique-name SQL constraint exposed absent domain validation; fixed under the common lock and added actual SQL/unit checks. Independent test records use different names.
- `135002cdc0e24443bfe5d929f328c661`: platform audit-fault fixture reused a successful batch name and was rejected before audit; corrected only that fixture's distinct name, retaining the500/fault-hit/rollback assertions.

The earlier69-test pass preceded final name-validation changes. The final70-test pass and22 SQL checks are the current-source results. Earlier D10514/14, D10626/26 and D10913/13 are preserved historical accepted packets; not rerun or added to a fabricated product coverage percentage.

## CI and remaining release gates

For exact published base3183b49c, [run48308568056](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48308568056) completed: ordinary API/SQL/private-media/frontend/browser/container job PASS; paired Core job FAIL at required private-source access. Remaining paired steps were SKIPPED, not passed. Overall CI remains failed. Owner/authorized Actions administrator must securely configure read-only Contents access to `AcademyDesk/PentaMini` as `PENTA_SOURCE_READ_TOKEN`; no credential was printed, reused or written here.

New implementation CI must be checked against its own published SHA. Mini original/private archive/full-suite blockers are not solved by this domain batch. No model source/weights/prompts/defaults changed.

All six original critical issue chains and BUG-AI-0001 remain OPEN. Mini/Plus/Pro remain production-unqualified; Ultra deferred. Still required: governed dependent operational conversations, positive all-role/16-family outcomes, grounded PENTA intelligence/unseen conversations, current combined browser/device/security/performance/visual acceptance, CI/private evidence and staging/migration/restore/rollback/release acceptance. No main merge, Azure, production data, paid resources or downloads.

Next: [D112 task execution binding](../HANDOFF/D112_TASK_EXECUTION_BINDING.md), Sol High.
