# D85 — explicit, source-backed predicate lists

5 December 2026; route Sol High. Existing enterprise/AI work continued.

## Proven defect and implementation

Academy base ca0df16ffccc4fb0f130bfbc2696045518d91227; Mini baseline
d9c20f86a9b0a1d4605ef6152a1c6a09de40ee6e. Both fetched feature tips matched local
before changes. All unrelated work/untracked files, models and evidence preserved.

D84 rejected an invented teacher but did not independently source-check scalar
statuses. A model-free baseline reproduction on an unrelated batch name proves
that a correct batch filter plus unrequested Scheduled was accepted. Private
.build-check/d85-baseline.json retains that actual pre-change result.

Mini implementation a01e2488749bd7cfdefdf80b252f53bfbb68e595 changes only internal
model arguments to evidence-predicate-list.v2: each filter is an explicit list
entry with mandatory field/value/current-request evidence, not an optional-field
template to complete. It validates names/subjects literally and dates/statuses
against canonical supported criteria. Unknown/duplicate fields, invented defaults,
missing evidence, contradictory roles and mismatched removals reject. No extra
filter is silently removed, corrected or replaced.

Explicit supported statuses/dates cannot disappear. Named/quoted identity
declarations cannot be omitted. Names, subjects and removal clauses are excluded
before checking other criteria. Unsupported status negation/OR is refused rather
than broadened or reversed. These are denial/completeness checks, not a keyword
tool router or universal natural-language understanding. Arbitrary names, complex
conditions, languages and freeform clarification still need broader acceptance.

Public academy-query.v1 plans and host tool permissions, tenant/actor authority,
clock/money, domain services, approvals, receipts and audit remain unchanged.
Two calls and96/768 stage budgets remain. No Academy application/frontend source
or frozen legacy Mini runtime file changed. The host's production Core pin is
not advanced; no model/default/tier promotion.

## Model-free validation

- 507 selected Linux Core tests PASS, zero failures/errors/skips, one existing
 Starlette deprecation. Includes31 new direct-wire criteria regression cases.
- 18 repair-window/connected-evaluation guard tests PASS; frozen14 cases/order,
 expected values, model profile and limits unchanged, independent D85 state.
- 11 transparent diagnostic transport tests PASS before model execution, including predicate-list schema
 and raw reply forwarding without rewriting, extra calls or budget changes.
- Initial8 test-wiring failures retained in d75-diagnostics/d85-initial.log/xml:
 seven missing schema-helper imports and one malformed-wire fixture accidentally
 made valid. Corrected test wiring; expected public plans/security checks retained.
- Staged secret-pattern scan and diff checks PASS. Existing frontend49, native
 query55 and combined API2816 results are historical; not rerun or claimed current
 combined-model acceptance because host/client production source did not change.

## Actual local 4B packet

Run ee51196cc29641469695ad2f9f78aa62; Mini implementation a01e248; Academy runtime
base ca0df16 plus source-bound runner registration/test changes. Source hash
6388910213e2e5b4cd4dfdd4c9637bf290eff2c12961137d7616ff03685046a7;
prompt568cc70c2f015812114c623d0146d737b7dfa5b21c69d76ad3ed7fe37b0ce518.

Uses unchanged cached4B weights SHA256
00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4,
cached images, CPU4/GPU0/context8192, at most28 completions,900seconds,
5GiB admission/768MiB safety guard and first-failure stop. D84 consumed state is
not reused. No downloads, SQL/customer data, Azure, paid compute or activation.
Raw completions, packet/source hashes and logs remain private. No source/runner/
probe/entry change was made during this attempt.

**Actual result:4/5 PASS,9 UNRUN, NOT ACCEPTED.** Nine complete replies captured.
Faculty correction, teaching subject, student switch and current-balance reference
pass. Calendar-person scope correctly selects filter:session. Arguments correctly
extract the teacher from the possessive qualifier, then append batch_name="null"
with evidence="null" and four different status predicates also citing "null".
No such evidence exists. Arguments/schema_validation rejects503; no execution or
silent field dropping. Both replies finish normally, well within their budgets.
This is not an observed truncation, timeout, host retrieval or authorization fault.

Nine UNRUN: batch refinement, natural date range, yesterday, saved absences Today,
class position, unavailable finance, staff clock-in, private contact, compound
write. The original D84 batch failure and D83 absence failure are not currently
verified fixed. Do not mix historical passes into a current14/14 claim.
Case durations58.903,40.090,45.111,23.599,68.943seconds; not qualified production
chat latency. Owned containers/network cleaned, cleanupErrors[], existing services
preserved, lease released. The single-attempt packet is consumed.

## Follow-up runtime inspection and observability

Read the genuine cached runtime source archive without modifying/recovering it.
Pinned common/arg.cpp maps --reasoning off to enable_reasoning=0 and
enable_thinking=false; server-context.cpp checks that flag. GGUF metadata reports
architecture qwen35 and name Qwen3.5-4B. Its7816-character chat template supports
enable_thinking, SHA2567f0e529032c25183bcd66c7f238da2d377f43be754a94e2725a58c4e16d2ed67.
This does not support the hypothesis of a different model or accidentally enabled
thinking. It is static inspection, not proof that the actual rendered prompt or
native grammar is correct. Pinned grammar tests show optional array endings;
there is no basis to assume maxItems means every slot is required.

The old transparent diagnostic captured responses but not the exact outgoing
messages/schema. After the D85 attempt completed, added evaluation-only bounded
request capture and request/reply hash binding.12 transport checks now PASS,
including exact forwarding, large-request truncation, rejected-profile/no-dispatch
and no capture of preflight template/token data;18 runner guards still PASS.
No model payload, answer or application behavior is changed by this observer.
Raw requests remain private and bounded64KiB each. Existing D85 executed-entry
copy/hash and scores remain unchanged; the new observer is for fresh diagnostics.
No further model run occurred on this observer in this batch.

Next: isolate the actual prompt/schema/runtime interaction with exact private
request traces and a bounded diagnostic, rather than another exposed phrase
exception or a larger-model assumption. Test schema comprehension/optional
predicates before resuming the unchanged product regression; then actual-model
protected host/SQL outcomes and latency. Preserve all first-failure evidence.

## Exact-source CI and release limits

Academy ca0df16 [run47518935362](https://github.com/AcademyDesk/AcademyDesk/actions/runs/47518935362):
ordinary API/SQL/private media/frontend/build/browser/runtime verification PASS;
paired Core job FAIL at required private-source credential. Secure read-only
PENTA_SOURCE_READ_TOKEN configuration remains an owner Actions setting; no broad
Git credential reuse, credential exposure or gate bypass.

Mini a01e248 [run47523443968](https://github.com/AcademyDesk/PentaMini/actions/runs/47523443968):
13FAIL,2141PASS,1SKIP,63ERROR,5subtestsPASS. All76 failed/errored rows report
FileNotFoundError for genuine original/private/Windows inputs; no unexpected
assertion failure in this run. No fake D: tree, archive/hash substitution, private
evidence upload or weakened assertion. Original accepted recovery is preserved.

BUG-AI-0001 and original six critical records stay OPEN. Mini/Plus/Pro remain
production-unqualified; Ultra deferred. Current actual-model protected host/SQL/
browser/device/staging outcomes, general clarification/record resolution, all-role
conversational write/compound parity, latency/capacity, secure CI private inputs
and measured eligible90% outcomes remain. No main merge or Azure deployment.
