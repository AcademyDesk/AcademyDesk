# D96–D106 protected 4B integration — 9 December 2026

## Source and scope

Academy app baseline acc7bc5718532b55fe189d8a8649cef686310cd3, existing feature
branch codex/penta-host-integration-20261030. Current tested Mini implementation
**d5f3e9052028cbfc9e9f2268709fd33d670b9260**, branch
codex/academy-conversation-core-20261123. Mini repairs are published; no main merge.
Academy production application code unchanged; QA fixture/runner and Mini query
argument contract changed. Existing app/domain work is reused, not rebuilt.

## Current measured model result

**14/14 PASS,0UNRUN,22 actual completions**, run dc8dd4c661a04a5097db81f0b9f2b7fa.
Source 334c8bd6766df0a1994016cd3412806904175c72f76e391dc78fa6d9248898e3; prompt e9fc12aff2cf502fe202bc026324f8b1732e91c5a07b3add1d01edd518fcae2a.
Ten read cases 8.665–17.860s,
mean 13.441s. Refusals are excluded from
this read timing. Historical CPU21.147–58.215s used an older source: no strict
A/B speedup claim. Single user/small exposed packet, not general chat/90% proof.

Same cached Qwen3.5-4B Q4_K_M weights00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4,
llama revision11fe02151f79c41d0d4af7da708755d73b9c0da6, original native75 build
39artifacts verified against receiptdd6c271bbef4ae44bc897d269b6f7b5ab63b150606eacc4688735f874a8fe1eb.
Cached CUDA base4b9ed5fa8361736996499f64ecebf25d4ec37ff56e4d11323ccde10aa36e0c43,
read-only native overlay, actual version/device/help and live CUDA-library proof.
No download, import or rebuild; no new image/weights/default activation.
Context8192/4threads/1slot; GPU99layers/batch128; --load-mode none/--cache-ram0
avoids resident weight mmap and unbounded retained prompt-state RAM. Guards remain
5GiB preload RAM/768MiB safety,4GiB model/256MiB Core,3750MiB preloadVRAM/128MiB
VRAM floor,900s,64MiB evidence,first failure/zero automatic retry/global lease.
The model has no public port; Core loopback publication serves only this fixture.

## Protected HTTP/Identity/disposable SQL result

**26/26 PASS,0UNRUN**, run 3cdee4a308924af59ee955ed1de709b3. 13 actual model completions. Owned cleanup errors0, original services preserved=true.

The26case packet authenticates six real Identity roles, denies current unsupported
roles/foreign tenant before inference, compares source teacher IDs/subject,
student correction, exact EUR90071992547409.91/INR5750.00/USD0.01, batches/calendar/
saved absences; verifies encrypted receipts/source audits, GET-only recovery,
unchanged money rows/totals, real owned-Core outage, optional-null Manual save,
history and different-actor receipt denial. Case-by-case failure/unrun rows remain
private. This is actual production query-planner transport, not QueryQaPlanner.
Static denials for Teacher/Student/Guardian/Platform are safety passes, NOT positive
AI feature parity for those portals. The packet does not cover authority revocation
or mandatory-audit fault injection on this combined model source; those remain open.

Existing scoped fixture fast path reused. Model-free SQL fixture smoke
986ec0b3ff974c0fa8361b8c268bd1e4 passes real Owner login/exact teacher source/cleanup.
C# build0warnings/0errors. Real host migration/runtime guard verifies86application/
7Identity migrations,453routes,442controller method/routes and10Identity routes.
Additional owned SQL limit2GiB RAM/2GiB writable disk,host managed heap512MiB;
private keys/SQL manifests live OUTSIDE Core's mounted run folder. Generated
credentials/tokens and raw evidence remain local, no committed test passwords.

Local API build includes the pre-existing untracked passive
apps/api/Intelligence/Penta/PentaAcademyReadContracts.cs, unchanged hash
79d014b24a5de14bde5e34697bc40d52752ff8f76ab9fdf982901ee10aacabdd.
D98-and-later packets explicitly bind that fact plus four actual assembly/runtime
artifact hashes. The declarations are not referenced by this query flow, but this
is NOT a bare-GitHub-only/release-reproducibility qualification. Preserve the file;
review ownership or exclude it transparently in a subsequent release build.

## Repairs and retained failures

Two real argument defects fixed in Mini: extra quotation punctuation absent from
source; normalized date values incorrectly reused as natural-language evidence.
Generation now constrains punctuation and original date spans from the SAME date
parser; final literal/semantic validators remain independent. No output repair,
clock inference, keyword tool routing, permission expansion or model replacement.

|Stage|Private run|Observed result / correction|
|---|---|---|
|D96|0e2a479e972a4770a27b825d0dc705c1|Internal-only Core publication failed; dual network/socket proof fixed|
|D97|561d9dfd839747f784b1f6e59f76a275|Missing process-scoped PowerShell invocation; fixed without changing machine policy|
|D98|9f997788d42f41b19a9bbb4f155c300a|768MiB RAM floor aborted CPU+SQL before fixture readiness|
|D99|c0ee28d6d4ea4e598a227c7849382ed3|7/8PASS,6UNRUN: evidence added quotes; strict final validator denied|
|D101|2284dfc3480441e4861bc8e298c5658f|Unsupported legacy no-mmap CLI; current load-mode none verified in pinned source/help|
|D103|1ab1862199ac4b2aa71f5337ed2734cf|3fe9ffb full14/14PASS,22calls; historical before date-span repair|
|D104|e223720f648d4a08a55ea46c4793d35e|17/18PASS,8UNRUN: canonical ISO evidence absent from natural source text|
|D105|dc8dd4c661a04a5097db81f0b9f2b7fa|Current d5f3e90 full14/14PASS,22calls|

D100/D102 were prepared but never executed; their unrun status is not a failure
or acceptance. Source-only test-launch errors, original native failures and all
raw request/reply captures remain private under .build-check. No retry reuses a
consumed experiment record. Initial new test mistakes (missing required status,
possessive evidence, case-sensitive expectation) were corrected against actual
source semantics; failed XML retained. Original query expectations not weakened.

571selected Linux Core PASS;218portable PASS (43normative schema,162context,
13evidence cases, overlapping Linux).51model-free host/runner/production gate checks PASS.
These counts are separate scopes, not an additive enterprise acceptance score.
CI now includes new host-ownership/GPU-memory guards; portable tests use constant
pinned metadata, with real artifact verification only in native preflight.

## CI and remaining production work

[Academy acc7 exact CI](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48115452348):
ordinary API/SQL/private-media/frontend/container lane PASS; required paired-Core
lane FAIL at missing private-source Actions access. Owner/authorized secure setup
of read-only PENTA_SOURCE_READ_TOKEN remains needed; no token is available locally,
no broad credential reuse or required-job bypass.
[Mini6c075 exact CI](https://github.com/AcademyDesk/PentaMini/actions/runs/48114932141):
full-suite FAIL,13failed/2248passed/1skipped/63errors,5subtestsPASS,76FileNotFoundError
summaries for genuine private/platform inputs. [Mini d5f3e90 current CI](https://github.com/AcademyDesk/PentaMini/actions/runs/48299011836):
13failed/2261passed/1skipped/63errors,5subtestsPASS,47.25s. All76 failed/error
summary rows remain FileNotFoundError; new tests pass. Full suite remains FAIL. No archive recovery restart, fabricated bytes/hashes/paths,
skipped assertions or private raw upload.

Existing five remaining workstreams are unchanged, with this real read integration
as progress within them:1governed operational chat execution and dependent student/
batch/enrollment;2positive all-role/16-family parity;3grounded PENTA5/Brain,unseen
language/clarification/multi-step outcomes;4combined browser/device,revocation/audit
rollback,capacity/latency and Orbit/Aura/Prism visuals;5CI/private inputs,original
critical chains/staging/migration/restore/rollback/release approval and onboarding.
Nine task descriptors exist (8protected adapters,1draft-only batch),all report
execution_enabled=false. Read denials are not delivered CRUD/compound actions.

All six original critical issue chains and BUG-AI-0001 remain OPEN. Mini/Plus/Pro
production-unqualified; Ultra deferred.90% has not been demonstrated against eligible
business outcomes. No Azure/paid compute/external inference/production data/main
merge/deployment/default or tier promotion. Next route:Sol High for protected
conversation/domain/security integration;Sol Medium later for routine visual work.

Mini published documentation tip c343f4bd598a6563071172bf9bff429f7515bdf9,
implementation d5f3e9052028cbfc9e9f2268709fd33d670b9260. Source unchanged by docs.
Next: [D107 operational conversation](../HANDOFF/D107_OPERATIONAL_CONVERSATION_2026-12-09.md).
