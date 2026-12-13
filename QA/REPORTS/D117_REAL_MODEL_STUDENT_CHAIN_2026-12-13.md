# D117 — real-model student, batch and enrollment acceptance

13 December 2026. Desktop / Sol High. Academy base
`c84d0f8aa5f25c8e189e49c87074cfd1705dd8d9`, existing feature branch
`codex/penta-host-integration-20261030`. Mini runtime/source stays at
`2cd6c304ab57c68edef46bd8464ebfc99e8697a5` on
`codex/academy-conversation-core-20261123`. This continues D116, rather than
restarting the audit. No main merge, Azure, paid/external inference, customer data,
model training or model/tier/default promotion.

## Scope and defects found

The new bounded driver combines the actual cached 4B model, existing Core task
transport, real Identity login, protected application services, disposable SQL and
the actual exported React application in installed Chrome. It does not substitute
API data, inject authentication tokens or repair model replies. The only response
fault injection discards one **real successful batch save** after fetching its
actual receipt, then requires GET-only recovery without another POST.

Two real integration defects were found; replacing the model would not fix them:

1. SQL Server `datetime2` reloads UTC ticks as `DateTimeKind.Unspecified`.
   Task history and recovered operation envelopes consequently serialized expiry
   without `Z`. The strict browser validator correctly rejected that history and
   kept approval disabled. `PentaTaskConversations.cs` now restores the UTC wire
   marker without changing ticks, with the same helper used by student, batch and
   enrollment operation views. Stored expiry/AAD values, expiry rules, domain
   authorization and client validation remain unchanged.
2. Manual onboarding serialized an untouched optional admission calendar as
   `admissionDate: ""`. ASP.NET JSON binding rejected it before the domain service.
   `student-onboarding/page.tsx` now sends `null` for the absent optional date;
   explicit dates are preserved. Required DOB and guardian/domain validation stay
   authoritative. Success still resets and returns to Student 360 with the existing
   notice; a domain rejection preserves the form and explanation.

The existing native student-chain reader was strengthened, not weakened: every
actual HTTP task expiry it reads must contain explicit `Z` and parse as UTC.
All original 40 checks and five concurrency races remain required.

## Red evidence and retained failures

Raw synthetic logs, model completions, receipts, screenshots and SQL witnesses
remain private under `.build-check`; no credentials or raw evidence are committed.

| Packet | Observed result |
| --- | --- |
| `574ea4bea4d34aa2b7e7a11ce4477592` | Original 768 MiB RAM safety guard stopped the first coupled run; not a model verdict or pass. |
| `1688cf9a05724c1fa7606d8c29941d18` | Driver used an incorrect theme accessible name; failed before model calls. Original driver snapshot retained, source-change marker false; not accepted. |
| `383d6bee906d455d956aa70024942a67` | Five actual completions and first three browser cases passed; approval stayed disabled after real SQL-backed history. Exposed UTC defect. |
| `255b4aea59cc4a2f8a70ae1375be07ba` | Strengthened native regression against the old API failed exactly at GET history's missing UTC marker. Old API SHA256 `6d58f910f9eda082d2df331d7474da5778aa668039cb136302de06787fca6fb7`. |
| `189866cbf7b84680afbf9394dab30e31` | Patched UTC API passed 12 browser cases with 11 real completions, all three actual saves and recovery; final Manual save returned 400. Overall FAIL; native final witness not accepted. |
| `34c0cd8ba9214d47a0a7b0eadb9d3e8b` | Separate model-free real-browser/Identity/SQL reproduction: 400 with binding error specifically at `$.admissionDate`; the only blank date field was admissionDate. Disposable resources cleaned. |

One initial harness compile namespace error and a diagnostic lease-name preflight
error were retained and corrected before runtime. The driver was corrected to use
actual theme labels. Host HTTP 201 can represent a persisted ERROR conversation
turn when Core is unavailable; acceptance requires the ERROR kind, explicit
unavailable message, retained saved outcomes and Manual path, not HTTP status alone.

## Current checks

| Check | Current result |
| --- | --- |
| API/test and SQL harness builds | PASS; zero warnings/errors; SDK 10.0.405, runtime/packages 10.0.16. |
| Full patched API suite | **2895/2895 PASS**, zero failed/skipped; packet `0d3a6ab81d414403aa17da03d55a1389`. |
| Strengthened protected student-chain SQL | **40/40 PASS**, including **5/5** mixed intake/Manual races, packet `208eace8993b4eb8b073fb70a03b2389`. Same patched API hash as full suite. |
| Actual Manual form behavior | **3/3 PASS**: absent optional date, explicit date, domain rejection/no false redirect. Controlled transport; distinct from real-browser proof. |
| Final frontend production build / TypeScript | PASS; installed Next 16.4.5, 90 static segments. Isolated loopback QA API/evaluation configuration only. |
| Affected onboarding ESLint | PASS. |
| Final combined real-model/browser/SQL packet | **PASS: 13/13 browser + 13/13 native checks**, 11 actual completions; packet `209620a95b454281a27cdae87240cd13`, SQL run `64a0791f5335466985dcc3671dda1690`. |

The accepted live packet ran 10:45:10–10:48:48 IST on 13 December 2026. It verifies:

1. Real login resolves AcademyAdmin and the current academy.
2. Actual 4B decomposes the prompt into exactly student, batch and enrollment;
   missing DOB/course remain missing and dependent IDs are not invented.
3. DOB follow-up edits the same intake draft.
4. Exact review, explicit approval and save produce the actual student receipt.
5. Real scoped course lookup/selection supplies the actual host reference.
6. The model changes only the unfinished batch name, preserving the saved student.
7. A discarded successful batch reply recovers by GET with no new POST.
8. Approved enrollment links the actual newly saved student and batch.
9. Model status reports only verified completed work (scope + dialogue: two calls).
10. Reload recovers all three receipts without redispatch.
11. Actual desktop Orbit/dark and 390px Prism/light views render without horizontal
    document overflow; screenshots inspected. Earlier D116 width/role matrix stays
    separately labelled historical evidence.
12. With Core stopped, an explicit persisted ERROR turn retains all saved work and
    offers Manual. No model call occurs after Core is stopped.
13. Manual intake with optional fields blank succeeds and redirects to the saved
    Student 360 notice while Core remains stopped.

Independent SQL verification confirms exact student/DOB/number, no invented email,
only the corrected batch/course/capacity, one Active linked enrollment, one
attributed completion audit per action, three encrypted succeeded operation rows,
the second Manual student, unchanged finance rows/totals and unchanged six Identity
users (no account/credential provisioning). All 86 application and 7 Identity
migrations applied; the owned database and login were removed. Source/export
hashes and original seven-container inventory remained unchanged, cleanup errors 0.

Private retained-byte witness SHA256:

- Browser result: `17126e3ba5a90cb7bba4cd4f780174af2b85c195f91d4b46864f6d3f7bb4a870`
- Native witness: `388f5ca5e62cf70bb4290f492da5ba40fdc98a0d05de05183367a9bd6a78f411`
- 205-file web source manifest (JSON): `c506b25677111ef7f3abbf06f40e16045e774f6b023ab26b77236dbaf36b3cf5`
- 662-file export manifest (JSON): `a8f4960f59db036384421e5404b02e8ff1356c6a1a8baf88da6d742ceebf1fac`

This is one genuinely integrated admin intake outcome, not all-role/held-out
qualification. The scripted native security/concurrency checks and actual-model
happy-path/correction/recovery/downtime checks remain distinct evidence classes.

The patched native 40 checks cover real Identity/HTTP/SQL intake, current authority,
anonymous/teacher/actor/tenant denial, optional adult/minor guardian data, duplicate
review, prepare/approve/execute/GET audit rollback, cancellation/expiry/replay,
tampering, dependency receipts, all-three linked commits, unchanged finance and
five mixed races. Its adjacent D116 build files are historical copies; the current
build logs, compiler-input witness and exact assembly hashes below bind D117.

Current binaries SHA256:

- API: `f0ff361e5dec47982cfdbf3c8029dce4de4e08c14bd566b5a1d4ad2b53c6c287`
- API tests: `cace7cdbd944a64afda0c6f38d33d9ace4cb2c9607b98c42b471886a61163fbc`
- SQL harness: `970642a1df77821f4d3a4a0e569b6678b3a94e40dc5dd9466902b5a4a2cc2dcc`

`d117-api-build-final.log`, `d117-harness-build-utc.log` and
`d117-api-inputs.txt` retain the actual current build proof. The unrelated untracked
`PentaAcademyReadContracts.cs` is excluded from compilation and preserved at hash
`79d014b24a5de14bde5e34697bc40d52752ff8f76ab9fdf982901ee10aacabdd`.
D116 client 14, task browser 7, shared shell 36, Mini selected Linux 111 and portable
81, and other SQL packets are historical accepted evidence, not new D117 passes.
Mini runtime/source is unchanged, so its selected suite was not needlessly repeated.

## Resource, privacy and fixture boundaries

Cached Qwen3.5-4B Q4_K_M SHA256
`00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4`,
qualified native sm75 libraries, 8192 context and temperature 0. No downloads of
weights, model activation or external inference. One isolated Playwright-core
1.64.1 package installed into D: test tooling; installed Chrome used without a
browser download or application dependency change.

Fresh source-bound packets retain the existing 5 GiB model admission, 3 GiB SQL
admission, 768 MiB RAM / 128 MiB VRAM safety, 3750 MiB VRAM admission, 900-second,
32 MiB evidence, 4 GiB model and 256 MiB Core limits. The shared validation lease
prevents overlapping local packets. Clean filesystem cache/known unused desktop
working sets are released between model, SQL and browser phases; no Windows
Update/antivirus service is stopped and no guard lowered.

The task fixture validates its explicit mode, bounded duration, parent ownership
and canonical loopback URLs. The original seven stopped containers are protected;
cleanup removes only exact owned labelled resources. The actual host uses Testing
task gates, loopback CORS/API and generated in-memory login secrets. Host secrets
and Identity keys stay in private D: TEMP **outside the Core-mounted packet**.
Native evidence must be copied and fsynced byte-for-byte, acknowledged by SHA256,
before the disposable database/login are removed. Raw model witnesses are never
recreated after cleanup. Frontend source/export and host/Core source hashes must
remain unchanged throughout the accepted packet.

## Exact CI and remaining release gates

Rechecked D116 Academy run
[48814237019](https://github.com/AcademyDesk/AcademyDesk/actions/runs/48814237019):
ordinary API/SQL/private-media/frontend/container job **SUCCESS**; required paired
private-Core job **FAIL** before checkout because `PENTA_SOURCE_READ_TOKEN` is
unavailable. Owner/authorized Actions admin must store read-only Contents access
to private AcademyDesk/PentaMini through secure Actions configuration. No token
was printed, a broad credential was not reused, and the required job was not skipped.

Mini exact 2cd6c304 run
[48813946334](https://github.com/AcademyDesk/PentaMini/actions/runs/48813946334)
remains **FAIL**: 2283 passed, 13 failed, 63 errors, 1 skipped, 5 passing subtests;
missing original archived private review/fixture/runtime-source inputs remain
unresolved. Existing assertions and original-byte/hash requirements were retained.

This intake slice does not qualify all four portals, all 16 outcome families,
PENTA's five intelligence layers or Academy Brain. Held-out wording, compound
partial failure/cancellation, revocation/audit boundaries with real-model transport,
minor guardian intake and concurrent sessions still require broader live acceptance.
90% is measured against eligible **completed business outcomes**, not prompt/tool
counts. Mini/Plus/Pro remain production-unqualified; Ultra deferred. Testing task
gates/defaults/catalog flags remain unchanged outside the isolated fixture.

BUG-AI-0001 and original BUG-DATA-0001/0002/0003/0010,
BUG-SEC-0001 and BUG-AUTH-REVOCATION-001 remain **OPEN**. Their linked final native,
device/security/staging checks, original private inputs, exact combined CI,
migrations, backup/restore/rollback, latency/capacity and pre-Azure gates are not
closed by local counts. No production-ready or 90% claim. Next: Sol High, D118.
