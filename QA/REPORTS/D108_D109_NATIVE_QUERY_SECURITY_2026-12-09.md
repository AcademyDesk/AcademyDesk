# D108–D109 actual-model query security — 9 December 2026

## Accepted result

**13/13 PASS,0UNRUN**, run 11586da2c0c44f4e848599fc2a750073;6actual production planner calls,
12actual model completions. Mini code d5f3e9052028cbfc9e9f2268709fd33d670b9260,
doc-only current c343f4bd598a6563071172bf9bff429f7515bdf9; source 334c8bd6766df0a1994016cd3412806904175c72f76e391dc78fa6d9248898e3.
No Mini source/weights/prompts changed. Accepted D10514/D10626 were not repeated.

Real ASP.NET TestServer protected HTTP pipeline/Identity and disposable SQL;
model transport is actual loopback HTTP through production PentaQueryPlanner.
No browser/physical-device or public ERP TCP-bridge qualification in this packet.
The QA decorator only pauses AFTER the real planner returns, never supplies or
repairs a plan. Actual plan source/runtime and exact teacher ID are verified.
Private fixture code changes stored test authority; PENTA gains no role/security tools.

|Check|Result|
|---|---|
|identity-source|PASS|
|encrypted-receipt-recovery|PASS|
|actor-preflight|PASS|
|tenant-preflight|PASS|
|role-preflight|PASS|
|module-preflight|PASS|
|actor-inflight|PASS|
|tenant-inflight|PASS|
|role-inflight|PASS|
|module-inflight|PASS|
|audit-inflight|PASS|
|audited-get-failure|PASS|
|domain-ledger-unchanged|PASS|

Current actor inactivity, tenant inactivity, Owner role removal and module snapshot
changes deny both a next request and saved-receipt recovery BEFORE inference.
After real interpretation, the same changes deny completion, preserve original
encrypted context/version0/pending request and leave no completed receipt. Pending
POST duplicates/GET recovery return409 without another planner dispatch. Required
completion-audit failure returns503 and rolls back state/receipt; required GET-audit
failure returns503 without audit commit/redispatch; restoring audit returns the exact
original receipt and records one recovery audit. Synthetic ledger invoice1000,
Reconciled600 and all source domain/financial rows stay unchanged. This does not
expand positive Teacher/Student/Guardian/Platform AI capabilities.

## Source-only host build and bounds

Explicit QA-only SourceOnlyApi.targets excludes the ONE unrelated local passive
PentaAcademyReadContracts.cs by exact Compile.FullPath, preserves original bytes
79d014b24a5de14bde5e34697bc40d52752ff8f76ab9fdf982901ee10aacabdd,
and fails if Git says it is tracked or its exact compile item cannot be isolated.
No application csproj/global build configuration is modified. Actual compiler-input
witness excludes it; every non-generated API input is Git-tracked. Runtime reflection
also proves AcademyReadContext absent. This resolves that dependency for THIS API
security build; D106's historical artifact caveat remains accurately recorded.
No general release/Docker/browser qualification is inferred from this scoped build.

Recipe (normal dependency cache already present; no restore/download):

    dotnet build QA/tools/SqlHarness/SqlHarness.csproj --no-restore -p:UseSharedCompilation=false -m:1 -p:CustomBeforeMicrosoftCommonTargets=D:/AcademyDesk-penta-host/QA/tools/SqlHarness/SourceOnlyApi.targets -p:PentaQaSourceOnly=true -p:PentaQaCompileProof=D:/AcademyDesk-penta-host/.build-check/d107-host/api-compile-items-ack.txt -o .build-check/d107-host/harness-ack

Build0warnings/0errors. Four compiled/runtime artifacts, target, compile-input list,
QA source, runner/probe and original preserved-file hashes bind the packet. Exact
current source snapshots and original raw witness retained privately.55model-free
runner/release checks PASS. Prior571Linux/218portable checks reused only after
verified d5f..c343 src/tests equivalence; no new Mini suite claimed.

Same cached native75 4B/context8192/4threads/1slot/GPU99/batch128/load-mode none/
cache-ram0,scope96/arguments768. Existing5GiBpreload/768MiB safety,3750MiBVRAM
preload/128MiBfloor,4GiB model/256MiB Core/2GiB SQL/512MiB managed host heap,
900s global/125s cases/64MiB evidence/2GiB SQL writable disk,lease,first-failure,
no auto retry and exact owned cleanup retained. No downloads/build of model runtime,
paid compute/Azure/production DB/default promotion. Original7containers preserved.

## Retained failures and evidence acknowledgement

D108 run08bb57e951f2449d811d55be84f8a7be remains **FAILED**. Genuine SQL log reports
13/13 and12real completions survive, but the coordinator missed the JSON before
normal guarded temporary-root cleanup removed it. Original JSON is unavailable;
it was NOT reconstructed, fabricated or retrospectively marked accepted.

D109 fixes the coordination: atomic source witness includes SQL-run/parent/source;
collector validates all cases and exact model counts, retains raw bytes with fsync,
then acknowledges their SHA256. Only then may the harness clean its temporary root.
Positive exact-byte/hash and negative no-ack witness tests pass. Current genuine
witness parent 11586da2c0c44f4e848599fc2a750073,SQL run ced0dd65f03349558081541a84438a4a; cleanup errors0,original services
preserved,lease released. No old experiment record reused.

Initial nullable warning, MSBuild's interpretation of Git's expected untracked-file
error, relative-item exclusion failure and RAM-preload rejection are retained in
private build/preflight records. Preflight rejected the misleading compilation
before loading; FullPath item removal and strict Git exit checks corrected it.
Resource guard was maintained and RAM reclaimed under standing owner authorization.

## Remaining work / next route

This completes the missing combined query revocation/audit checks, not enterprise
or90% acceptance. Browser/demo/device, broad/held-out intelligence and latency,
positive all-role16-family parity, existing critical issue chains and staging/
restore/rollback/release remain. Nine operational task descriptors still expose
execution_enabled=false;8protected adapters and1draft-only batch need governed
conversation preparation/review/approval/domain execution/receipts, starting with
student -> batch -> enrollment. Reuse existing services, never merely flip flags.
Manual and Orbit/Aura/Prism visual parity remain part of the existing ledger.

Academy4b093e5 exact CI48300736763 ordinary lane was still running at observation;
paired-Core lane fails private-source Actions access. Mini c343 exact CI48300121248
fails13/2261passed/1skip/63errors,5subtestsPASS;76FileNotFoundError summaries need
original private/platform inputs. Secure read-only Actions setup and genuine inputs
remain blockers; do not skip gates, reuse broad credentials or fabricate archives.
All six original critical records and BUG-AI-0001 OPEN. Mini/Plus/Pro unqualified;
Ultra deferred. Next:Sol High, governed operational conversation, plus real browser
acceptance; no main merge/deployment or paid provisioning.
