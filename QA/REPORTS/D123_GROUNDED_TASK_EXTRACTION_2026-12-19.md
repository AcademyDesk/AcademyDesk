# D123 — grounded task extraction and native decoding

19 December2026. Academy base `fc639380201c14efab9bd54a8d7fccffe837f604`;
Mini base `40d1e07b4356f7d7b052377f7241166de27d7824`. Existing feature worktrees only.
Desktop owns both repositories. No main merge, paid/Azure compute, production data,
external inference, downloads, training or model/tier/default promotion.

## Root causes and bounded change

1. The pinned native schema converter (`common/json-schema-to-grammar.cpp`,
 `_build_object_rule`, revision11fe0215, source ZIP SHA256b6dfbe44) emits optional
 object properties in catalog order. In the batch schema CourseId precedes
 Capacity, while the actual prompt supplies capacity then course. Once Capacity
 is generated, the model cannot return to CourseId in that grammar. The prior
 object-span attempt reproduced omission and unrequested following fields. This
 is an orchestration/schema mismatch, not evidence that changing model size fixes it.
2. Strict JSON syntax and tool selection do not establish scalar provenance.
 Added default-off `PENTA_TASK_EXTRACTION_ENABLED=1` candidate with internal
 `academy-task-extraction.v1`: model selects lists of field keys and exact source
 quotes; code verifies whole-word literal occurrence and builds typed values.
 Required-but-missing fields remain absent. Lists allow arbitrary field order;
 duplicate fields/targets/bindings, wrong references and unknown keys are rejected.
 No fabricated scalar values, guessed dates, authority fields or outputs are accepted.
3. An indexed-span array prototype proved unsuitable for this model: it selected
 clauses instead of values. Replaced it with exact quotes, retaining the failures.
 New references are typed bindings to declared step outputs; actual IDs still come
 only from independently verified host receipts. Existing host wire remains
 academy-task-dialogue.v1, approval/authority/domain/audit controls unchanged.
4. QA now retains the exact schema and its SHA256 for each real completion/failure,
 in private synthetic evidence only. Native budgets, context fit, response parsing,
 lease/quarantine, whole-plan admission and first-failure/resource limits unchanged.
 Runtime source acknowledgement now includes task_extraction.py (five files).
 The default legacy path remains; no silent fallback or provider retry.

## Current results

- Selected Core/API/extraction/admission/reply/inference tests: **159/159 PASS**,
 one existing Starlette warning. Packet cd1a356011d2435c9aefcb9b9c6cde9f.
 New36 cases include literal source, invalid/unknown/duplicate fields, both field
 orders, exact money/zero/Indian grouping, Unicode, references, completed history,
 default path compatibility and opt-in API. Five hash-verified cached wheels reused
 for offline schema validation; zero downloads, separate D: test target.
- Actual cached4B + real Identity/protected API/disposable SQL teacher→batch:
 **5/5 PASS**,3 planner calls/6 completions. Missing surname, follow-up, exact
 approved teacher save, dependent separately approved batch using supplied CourseId
 and verified TeacherId, both GET-only recoveries, accurate saved status and
 unchanged Identity/student/enrollment/1000 invoice/600 Reconciled ledger.
 Post-witness checks require exactly FirstName initially and exactly Name,
 Capacity,CourseId for batch; no unrequested optional batch fields.
 Packet88748e9b203e43b28dd34408aa0f6210, SQL95a06a3607624db496a94861ba39bb32.
 All six exact schemas/completions independently validated with Draft202012Validator;
 schema hashes match the actual provider witness. This is native/API/SQL, not browser.
- Actual cached4B current context/security **7/7 PASS**,5 planner calls/15
 completions. In-flight tenant/role/module revocation denied; concurrent distinct
 person/requests/history isolated; unknown caller authority fields refused before
 dispatch; no domain or finance changes. Packetd981487a0e0c4f65883464af9f3f4c6b,
 SQLac536bdc1d644d6f85a41b694d804466, witness SHA256
 f301439bf86e6b49bdfe2c49a122a44311efd167ac5a8d7b09fc5d6a10e2e92d.
 Overall envelope/source/export/original-seven inventory/owned cleanup PASS.
 All15 exact schemas/completions independently validated after the run; no retry.
- Both packets use identical Core source bundle
 62b738ba3c7715be110e46d749f4ff27a032d2d2e07d176a725b9fe1d09d7ca4,
 cached Qwen3.5-4B Q4_K_M weights00fe7986 and pinned SM75 native overlay. Across
 these two accepted packets:8 planner requests/21 completions, no native grammar
 error. This is bounded task-path mitigation, not proof of global native stability.
- Teacher packet uses harness77e4f63c (before atomic publication repair); context
 uses rebuilt harness801f5d06419d950bba64bfe784e3db6e8b0d861a5473ce8feafe670524bde116.
 Product API e3b6703b and Core source are unchanged between those packets; only
 QA witness publication/acknowledgement changed. Neither is browser acceptance.

## Evidence publication race and failures preserved

Object-span prototype46b5c9be failed3/5: still omitted course and copied the same
capacity into unrequested fields. Array-index prototypeec526b4b failed0/5:
wrong ranges. Unit setup failure10810a99 lacked Linux schema dependency; reused
cached original wheels. Two default-call-shape tests failed in7aeb62ca; restored
unchanged default API call shape, preserving all original assertions. No question,
acceptance assertion, native limit or model weight was weakened.

First quote-source context packet99f0ddf6 passed all7 application checks, but the
outer envelope FAILED because the reader opened an empty in-progress witness.
Original728 bytes recovered after validating parent/source/run binding, SHA256
4488f7f7e867eb9d462522628dabc0218a63e3d9ee8a67a2a0c0ad86a7e98fdc;
no acknowledgement fabricated and original failed result left unchanged.
Publisher now writes/fsyncs a new pending file then atomically renames without
overwrite. Node acknowledgements are likewise durable and atomically renamed.
A rebuilt SQL harness has zero warnings/errors. API and API-test assemblies are
byte-identical to D122 (e3b6703b/fb0fa95f); application source unchanged. Existing
2909 API/40teacher SQL/36client/13browser baseline retained, not rerun or relabeled
as new. Current guard suite additionally rerun:65/65 PASS. Witness publication changes are QA-only.

## Limits, CI and next work

The new grammar has passed the bounded teacher scenario without the prior empty
stack error; this does not certify every native schema or a global engine repair.
Quote occurrence cannot prove every semantic attribution. Relative/natural date
normalization and name-to-ID resolution are not added: dates currently need ISO,
booleans true/false/yes/no and enums supplied supported values. Held-out ambiguous,
multilingual, quoted-removal, injection, mixed traffic and large-school capacity
acceptance remain. Current clears remain protected draft edits and require the
same host validation/approval; no grant of permissions or financial rules.

The previous Academy exact [run50478237004](https://github.com/AcademyDesk/AcademyDesk/actions/runs/50478237004)
ordinary job SUCCESS; paired job failed required private source credential.
Mini base40d1e07 [run50478176852](https://github.com/AcademyDesk/PentaMini/actions/runs/50478176852)
FAILED:2295pass/13fail/63errors/1skip/5subtests. Original private review/curriculum/
template/Windows plan inputs are unavailable in CI; source archive exists locally,
not proof of CI availability. No archive/hash reconstruction or skipped assertions.
Dedicated read-only PENTA_SOURCE_READ_TOKEN remains an owner/Actions-admin action.
New publication exact SHAs/CI are recorded separately after synchronization.

Next: full existing student→batch→enrollment regression under the opt-in decoder,
held-out/current-role outcomes, then five remaining existing adapters (enrollment
update/transfer, class create/reschedule, payment collection). Do not rewrite
backend services or repeat unchanged visual/build work. All-role16families,
PENTA-five/Brain, original critical/device/staging/upgrade/restore/rollback gates
remain. BUG-AI-0001 and original six critical chains OPEN. Mini/Plus/Pro unqualified;
Ultra deferred;90% usage/100% permitted coverage unmeasured. Sol High next.

Published Mini candidate: `b859e6ab0518fc6f79673db2c493a50b5c39f22f` on `codex/academy-conversation-core-20261123`; remote verified equal,0 ahead/0 behind. Publication does not enable the default-off flag.
