# D120 — readable, protected batch reviews

18 December 2026, Desktop / Sol High. Academy base
`53eb5cba48d67c63e49a85d23cf405ed4efea00c`, existing branch
`codex/penta-host-integration-20261030`. No main merge, Azure, paid inference,
production data, model loading, training or tier/default promotion.

## Change and security boundary

The operational batch review previously displayed raw course/reference UUIDs.
`PentaTaskConversations.Batch.cs` now resolves course, optional branch and teacher
names from the server-resolved academy, after current actor/tool/session/plan
checks, within the existing serializable domain/Identity transaction. Names are
stored with the exact IDs in the protected operation body, rather than supplied
by the model. Preparation still validates the existing domain request first.

Names are a review-time snapshot: later record renames do not silently change
what was reviewed. Actual record IDs remain authoritative. Approvals, payload
digests, revisions, expiry, mandatory audits and domain validation are preserved.
A legacy encrypted operation without the optional snapshot can acquire scoped
names during authorized recovery without changing its approval identity.
Unavailable reference resolution fails before any committed operation write.

The client displays these names, retains IDs in the separate Record references
disclosure, rejects malformed/mismatched/downgraded labels, and includes labels
in its explicit-review binding. Reload still requires fresh unchecked consent.
Legacy hosts without labels retain the ID-based review. Labels and personal
details are never added to browser recovery storage: it retains scoped UUIDs only.

## Current-source verification

| Check | Result | Private local evidence |
| --- | --- | --- |
| API/test and SQL-harness builds | PASS, zero warnings/errors | `.build-check/d120-api-test-build.log`, `d120-harness-build.log` |
| Full API suite | **2895/2895**, zero failed/skipped | `.build-check/d120-full-1d4979787b5846fd9d9aad44c1f4afe1/` |
| Protected batch / real Identity / disposable SQL | **52/52**, includes **5/5** mixed protected/Manual races | `.build-check/d120-native/a42389762d724a1ca6100f0128c6dae1/` |
| Full new-student → batch → enrollment / real SQL | **40/40**, includes **5/5** mixed intake/Manual races | `.build-check/d120-native/6f8741da5dbd48579904dba5feb06625/` |
| Actual task client and Manual intake form | **30/30** (27 task + 3 form) | `.build-check/d120-client-tests.log` |
| Isolated Next production export / TypeScript | PASS; 90 segment aliases | `.build-check/d120-web-result.json`, `d120-web-build.log` |
| Affected frontend ESLint | PASS from `apps/web` | actual local command, exit 0 |
| Native Chromium / actual exported React | **7/7** intercepted synthetic-transport cases | `.build-check/d120-task-browser/2026-12-18T05-27-21.612Z-12524/` |
| Legacy Phase 1 QA documentation validator | BLOCKED before checks: missing private `QA/EVIDENCE/logs/observed-checks.json` | `node QA/tools/validate.cjs`; no substitute evidence created |

SQL batch run `fcc3fe6278a54be58f67ca3b0be5c536`; chain run
`bc52cd933afe495faaa9e1bda3d09888`. Both applied all **86 domain + 7 Identity**
migrations, verified scoped runtime SQL login, retained source hashes/runner/logs,
removed only their owned databases/logins/labelled containers, and preserved the
original seven stopped containers exactly. Both witnesses report unchanged source
and preserved inventory. No pruning, service promotion or customer database access.

New native coverage includes absent optional labels, exact three-reference labels,
legacy encrypted recovery, protected name snapshots across course/branch/teacher
renames, approval/save of the exact IDs, and actor/tenant denial of labelled
receipts. Existing stale/tampered approval, role/subscription revocation,
required-audit rollback, discarded-reply recovery and concurrency checks pass.
The chain additionally verifies real linked student, batch and enrollment rows,
guardian requirements, duplicate/cancellation handling, and unchanged finance.
The ten races are included in the 52 + 40 totals, not additional cases.

Browser cases cover **320, 768 and 1440 px**, each in deliberately selected and
asserted **Prism light / Orbit dark**, plus lost-success GET recovery. They verify
readable review names, IDs in disclosure, consent reset after reload, three
individually approved saves, GET-only recovery and no document overflow/errors.
Desktop screenshots in both themes and the phone light screenshot were inspected.
Mobile reviews remain below the conversation in the responsive inline layout;
these desktop Chromium viewports do not replace physical-device acceptance.
The browser transport is invented and intercepted; it is not real-model/SQL
evidence. Native SQL uses the existing scripted planner; it does not qualify model
understanding. The isolated build alone enables local evaluation and uses a
candidate-only tracing root for the existing dependency junction; application
flags/configuration and dependencies are unchanged.

Exact accepted binaries:

- API SHA256 `fc899be3af04fad6a44782a83bbbc1a859bf8d025ada1f80ef436353fea4f4c4`
- Harness SHA256 `e38f7a19ef7a0b627bf2a30eede057e96747be204c9d92b7992c703e2823105e`

The explicit source-only compile import excludes only the preserved unrelated,
untracked `PentaAcademyReadContracts.cs`; its original SHA256 remains
`79d014b24a5de14bde5e34697bc40d52752ff8f76ab9fdf982901ee10aacabdd`.
No evidence/build/model files are staged. RAM guards remained unchanged (3 GiB
admission, 512 MiB safety); working-set trimming preserved apps/documents/data.
Docker was started from its existing per-user installation; all original
containers remained stopped. Initial lint invocation used the repository root
without the web config; corrected working-directory invocation passed. No failed
product assertion or relaxed test/guard was hidden by these setup corrections.

## CI, inherited results and launch status

The exact D119 run [49982518054](https://github.com/AcademyDesk/AcademyDesk/actions/runs/49982518054)
now has a **successful ordinary API/SQL/private-media/frontend job**. Its required
paired Core job **failed** at private source access: a dedicated read-only Contents
`PENTA_SOURCE_READ_TOKEN` remains an owner/Actions-admin configuration requirement.
No broad credential was reused, printed or committed; no required job was skipped.
The successor D120 exact-SHA CI must be observed after feature publication.

Mini remains `d8904905ec445d68729fcd85b2d4a9408f42862b`, runtime `d509469d`.
No unchanged model packet was rerun. D118 actual 4B guardian/intake acceptance and
D119 19/19 live task-security checks are retained historical results, not new D120
model verdicts. Mini full CI [49076077507](https://github.com/AcademyDesk/PentaMini/actions/runs/49076077507)
still has 2285 passed, 13 failed, 63 errors, 1 skipped and 5 passing subtests;
missing original private archives/review inputs must not be invented or bypassed.

The historical Phase 1 documentation validator also cannot start in this checkout:
its original private `observed-checks.json` is absent. Its inventory/evidence
bindings are historical and cannot truthfully be replaced with today's commit or
copied from another source without review. No legacy consistency PASS is claimed;
original evidence recovery/current source applicability needs separate resolution.

**Not production ready.** Testing-only/default-off; Mini/Plus/Pro remain unqualified,
Ultra deferred; 100% conversational coverage / 90% routine usage remain unproven.
BUG-DATA-0001/0002/0003/0010, BUG-SEC-0001, BUG-AUTH-REVOCATION-001 and BUG-AI-0001
remain OPEN. Remaining work includes live in-flight tenant/role/module and
context/injection outcomes, all-role/16-family/PENTA-five/Brain coverage,
graph-level cancellation, private-input/CI, physical-device and staging,
restore/migration/rollback/capacity gates. Continue from
[D121](../HANDOFF/D121_SECURITY_AND_OUTCOME_ACCEPTANCE_2026-12-18.md), using Sol High.
