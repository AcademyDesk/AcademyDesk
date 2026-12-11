# D114 — verified results across conversational task steps

11 December 2026. Base `04148b16b6d3fc8cfda085b0a2cb2636e611ec68` on `codex/penta-host-integration-20261030`. Desktop implementation and native acceptance; no main merge, Azure, paid compute, production data or model promotion.

## Result and boundaries

The host can now continue a task conversation after an explicitly approved batch is saved. It derives the produced BatchId from the existing encrypted operation receipt, checks the real tenant-scoped batch and attributed completion audit, and carries that identity into the dependent enrollment preparation payload. Completed work cannot be rewritten or executed again through a new request. Unfinished work can be corrected without losing the original receipt or committed identity.

This is **not enrollment execution**. The dependent preparation endpoint returns `ready-for-host-validation` and `ExecutionEnabled=false`. The existing enrollment domain workflow must still validate, approve and execute it. The SQL scenario starts with an existing synthetic student; it does not demonstrate student creation. The planner is scripted; this packet does not qualify 4B reasoning, browser UX or the 90% target.

## Implementation

- `PentaTaskConversations.Results.cs`: existing committed rows are the durable result ledger; no model/browser-supplied result IDs, second unaudited ledger or database migration. Verify actor/academy/session, encryption purpose, current authority, tool/step revision, canonical original payload, actual batch and execution audit before constructing internal `PentaTaskHostResult`.
- `PentaTaskConversations.cs` / `PentaTaskDialogue.cs`: verify results before interpretation and again under the completion transaction, protect completed/affected steps, show saved versus pending outcomes truthfully and prevent cancellation from claiming committed work was undone.
- `PentaTaskConversations.Batch.cs`: unexpired prepared/authorized operations remain frozen. After success, unrelated turns/edits may continue while the exact step/payload/authority remains protected. Original GET receipts and idempotent execution replies survive unrelated corrections.
- Protected bearer-only/no-store GET `tasks/conversations/{conversationId}/steps/{stepId}/preparation`: current host authority, owned session, no concurrent pending model turn, verified dependency IDs, mandatory read audit. It performs no enrollment write.
- Independent `Penta:Tasks:ResultCoordinationEnabled` requires the existing Testing-only batch gate. Default-off; no appsettings activation, public model-request contract change or model catalog execution flag change.
- Existing SQL runner/CI adds `PentaTaskResults` with an exact 21/21 completion witness; retains the original 45/45 batch/race guard.

## Current-source acceptance

| Check | Result |
| --- | --- |
| Fresh source-only API/test build and SQL harness build | PASS; 0 warnings / 0 errors |
| Full combined API suite on published c7dfef39 implementation | 2866/2866 PASS; zero skipped |
| Affected task, batch-field and loaded servicing subset | 125/125 PASS; zero skipped; included in the full total |
| New actual Identity/protected HTTP/disposable SQL packet | 21/21 PASS |
| Existing protected batch packet on the same API/harness | 45/45 PASS; 5/5 protected/Manual races, one 201 and one 400, no 429 |
| Verified dependency and retained receipt | Actual BatchId/ReceiptId, one batch, zero enrollment writes; old execute retry does not redispatch |
| Denials/failures | Anonymous, Teacher, other actor; completed-step replay/edit; corrupt encrypted result; missing completion audit; mandatory read-audit failure all guarded |
| Resource and source preservation | Original seven container IDs/images/stopped states preserved; only owned SQL/container removed, lease released; source hashes unchanged |
| Changed CI PowerShell and completion guard | Parses; actual 21/21 log accepted, partial count rejected |

Both native runs execute on the qualified D: SDK10.0.405/runtime10.0.16, private synthetic temporary storage outside Git and unchanged 3 GiB admission/512 MiB safety/480-second bounds. Unrelated untracked DTO remains byte-identical and excluded; the original 45-check packet also verifies runtime exclusion. No model inference/download occurred in D114.

Private evidence under `.build-check/d114-native`:

- Results packet `a92f5fbcb2c64c06b8941dd89488c8d0` → SQL `831288a6d00746eba2e07525afda6d56`.
- Original batch packet `0d30e9e6c1df4e32988b8f685fc9c32d` → SQL `297dbcdfd52647b6971d48882cbac826`.
- API SHA256 `5331649b182baada4e52cb487e1625c2cbc8a9d72fd7bb5e70cdd62998f51e7b`.
- Harness SHA256 `f789f1654d012cfcac050abb93d20b74d5f1d5e97b4eee2c03329689984cdfff`.
- Build/test logs, TRX, compiler inputs, exact runner/source snapshots and runtime/inventory manifests retained privately. The workflow-only edit was separately parsed and checked against the genuine completed log.

Full combined-suite packet `2f71cea0d64845f685a591c708a5d188` is bound to published implementation `c7dfef39846e2060686b49291dea70fcea958675` and the same API/harness hashes above. Test assembly SHA256 `3c6619c11e7477c3afe6d43f04f0bc7f8e8fbb12fa7171749bb2a92fb552d5c3`. Its TRX independently records2866 total/passed,0failed/skipped. Evidence remains private in `.build-check/d114-full-2f71cea0d64845f685a591c708a5d188`. The125 subset is not added to2866.

## Retained failures and CI

- Packet `75c685a01c2a4a17abcde4c538a1a604` had a successful native 21-case console run but its collector incorrectly expected22. It remains **FAILED**; the corrected collector ran afresh for the accepted packet above.
- Packet `58e80aae4d434e519aca87969e0db8ca` refused startup below the unchanged3GiB admission guard. No SQL started. Authorized cache/working-set cleanup preceded a fresh bounded run.
- A local attempt to parse the workflow with Python found PyYAML unavailable. No dependency was installed. Parsing all shell blocks as PowerShell was corrected to parsing only the changed PowerShell block; bash was not reclassified as PowerShell and no product change was needed.
- At review, [D113 exact CI48749884821](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48749884821) had passed strict dependency audit, API tests, npm audit/types/lint and harness build; ordinary SQL remained in progress. Its paired Core job failed the required private-source access gate. This is not a whole-run pass. D114 requires its own exact-SHA CI; newer publication may cancel the parent run.
- The initial full-suite512MiB process heap exhausted memory and was stopped after verifying ownership. The fresh1.5GiB packet `4b9754b27ec64f96b419c6eff1d1d50f` aborted with testhost out-of-memory after2708 passes; it remains FAILED and is not full acceptance. The unchanged full suite then passed2866/2866 on a fresh bounded3GiB process heap, retaining3GiB admission,512MiB system safety and180-second time guards. No assertions/source were weakened.
- [D114 implementation CI48753001287](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48753001287) passed production guards, strict NuGet audit, API regressions, npm audit/types/lint and harness build; SQL was still in progress at final observation. Its required paired Core job failed private-source access. The report-only follow-up has identical application source but still needs its own exact-SHA CI observation.
- D113 full2861/2861 remains the prior servicing-source baseline. Current D114 full acceptance is2866/2866,125 affected subset and21/45 SQL packets; historical totals are not combined.

## Next and production status

Continue real student intake → batch → enrollment with the existing domain services, resolved approval labels, premium central chat/review/recovery UI and actual4B compound/unseen evaluation. The dependent preparation endpoint alone must not be exposed as an executed outcome. Retain positive all-role/16-family, PENTA5/Brain, security/device/performance and staging/migration/restore/rollback acceptance.

Required private Core source access (`PENTA_SOURCE_READ_TOKEN`) remains an owner/authorized Actions-administrator action; no credential is available in the local task. Never print/reuse broad Git credentials or skip that job. Genuine missing private Mini archives remain unresolved, not reconstructed. Six original critical chains and BUG-AI-0001 remain OPEN. Mini/Plus/Pro unqualified; Ultra deferred;90% unproven. No production release claim.

Next: [D115 operational dependency execution](../HANDOFF/D115_OPERATIONAL_DEPENDENCIES_2026-12-11.md), Sol High.
