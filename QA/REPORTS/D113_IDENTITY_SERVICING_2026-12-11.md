# D113 - Identity security servicing and release-audit repair

11 December 2026. Base c5cadad97d0e9507f02a4816e6f3cde47e3813a8. Existing feature branch/worktree; no main merge, Azure, paid compute, production data, model changes/loading or tier promotion.

## Problem and correction

[Exact base CI48743641203](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48743641203) failed strict NuGet audit with NU1902 for the10.0.12 Identity packages. The separate private-Core job also failed missing source access. [Microsoft's reviewed advisory GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc) identifies10.0.16 as the fixed .NET10 Identity/runtime servicing release.

- Updated the API, API tests and SQL harness Microsoft10.0.12 servicing references to10.0.16; PKCS10.0.13 to10.0.16, preserving the previous minimum fix.
- Pinned repository/CI SDK10.0.405 and SDK/runtime container tags10.0.405/10.0.16. Added actual container runtime-version capture/assertions to the existing verification workflow.
- Added loaded Identity EF/Core/ASP.NET assembly and executing-runtime tests. Current Identity Core resolves through the patched shared framework, not a standalone Core NuGet entry; package declarations alone are not qualification.
- Kept NuGetAudit=true, NuGetAuditMode=all and NU1900-NU1904 warnings-as-errors. No audit suppression, weakened assertion or model permission change.
- Installed the official SHA512-verified SDK privately on D:, with candidate package/CLI caches and synthetic private temp storage on D:. The existing globally installed SDK/runtime and original model artifacts were preserved. The old global runtime is not the qualified runtime for this candidate.

## Current results

| Check | Result |
| --- | --- |
| Solution and SQL-harness strict dependency restore/audit |PASS |
| Source-only API/tests and SQL harness build |0 warnings /0 errors |
| Full API suite on actual10.0.16 runtime |2861/2861 PASS;0 skipped |
| Protected batch HTTP/SQL packet |45/45 PASS,5/5 protected/Manual races201/400,one batch/audit,no429 |
| Session revocation repair |36 requests/36 cases,0 policy gaps; bounded PASS |
| Refresh concurrency |25 real helper HTTP requests/four controlled overlaps; one refresh per group,late401 reuse,one successful mutation,expired waiters401/no replay; SQL PASS |
| Existing production acceptance guards |15/15 PASS; original critical gates remain OPEN |
| Owned resource cleanup |All three SQL runs removed their exact owned database/login/container; original seven IDs/images/stopped states preserved; lease released |
| Linux image build/startup/version and new exact-SHA CI |PENDING remote execution; source wiring is not a runtime pass |

Refresh uses the existing actual frontend api.ts helper through a controlled Node VM and real Identity/HTTP/SQL. It is not browser/Web Locks/device qualification. Batch planning remains scripted in this packet; no real model reasoning or90% outcome claim. No original critical issue was closed.

Private native packets and SQL runs:

- Protected batch9899df5e94cf4062a0952ce467d54c50 -> SQL6c562059e7a4433da89be9db3b303434.
- Session81df7ee666fb4f96ab268dde6eef63d5 -> SQL95a6d48f604f4c4580c36ff48c5aa78b.
- Refreshbe327b3c1c2f43f89e7e5a4669ebdd94 -> SQLe5f1d0537e3548bfabc450cfbbf33669.
- API SHA2569b0d7b6a725060c1619f59d80bd60cb29bde1cb4353440cd81240f34bc28ddfa.
- Harness SHA256511a52bbd4a58e265bddd3b31180696db5042db6d483fc1bfa78ab9043082abe.

Evidence, source snapshots, exact runners, compiler inputs, runtime lists, restore/build/test logs and TRX remain private under `.build-check/d113-servicing`. Native packets bind the six servicing implementation/test paths and the original base; the added global SDK selector was separately verified with dotnet --version10.0.405. The unrelated untracked DTO remains byte-identical/excluded and QA evidence is not committed.

## Local continuation

The new global.json requires SDK10.0.405 or a later servicing patch in the same feature band. This laptop's qualified isolated executable is:

```powershell
$dotnet='D:/AcademyDesk-penta-host/.build-check/d113-servicing/sdk/dotnet.exe'
& $dotnet --version
& $dotnet --list-runtimes
```

For restore/build, retain D:-only DOTNET_CLI_HOME/NUGET_PACKAGES/NUGET_HTTP_CACHE_PATH/TEMP and the prepared NuGet.Config with the existing cache as read-only fallback. Do not silently qualify a run on the old global10.0.12 runtime. Keep source-only QA fresh-build/runtime exclusion proof,3GiB admission/512MiB safety guards,480-second SQL caps,2GiB owned SQL and exact cleanup. Existing model/servicing SDK binaries and original containers are not disposable test containers.

Official SDK archive:303609984 downloaded bytes, SHA512 verified against Microsoft's release metadata,812161521 extracted bytes. Candidate package cache measured127512407 bytes on disk at verification. No model weights were downloaded; no global SDK install. The existing locked TypeScript5.9.3 was copied from matching D: caches for the unchanged refresh helper; its library hash/version was recorded, with no frontend package download or source change.

## Retained failures

- Initial full suite2859 PASS/2 FAIL: private-key tests correctly rejected TEMP beneath a Git repository. Moved synthetic temp to a separately owned/private-ACL D: directory outside the checkout. Production key-storage safeguards were unchanged; rerun2861/2861 PASS.
- Native4879f9d74dae470bb0c229b28226fd33:3GiB guard refused startup; no guard reduction or SQL run. Authorized cache/working-set cleanup preceded the fresh run.
- Native865c454f2ca646bdadf67301738f38f3: refresh helper could not start because this checkout lacked TypeScript. Restored the exact locked cache, retained all assertions and reran successfully. Failed run and owned cleanup remain recorded.
- An inspection initially expected Identity Core as a standalone NuGet entry; the updated graph correctly supplies it from Microsoft.AspNetCore.App. Actual loaded assembly/runtime guards verify the fixed version.

## Remaining blockers

Observe this publication's exact CI; the private paired-Core source token remains an owner/authorized Actions-administrator action. Genuine original/private Mini archives, the existing six critical chains/BUG-AI-0001, model/role/outcome coverage, browser/device, staging/migration/restore/rollback and release gates remain open. This servicing fix does not complete conversational coordination or qualify production. Mini/Plus/Pro remain unqualified; Ultra deferred.

Next: [D114 result-aware coordination](../HANDOFF/D114_RESULT_COORDINATION_2026-12-11.md), Sol High.
