# D131 — Student/Guardian natural-language portal reads

Desktop sole owner; Sol High. Feature branches only. The finite three-read
Student/Guardian integration is accepted on the source-bound local checks below.
This is not whole-product or production model qualification.

## Scope and implementation

The Student/Guardian composer previously used `portalPrompt()` fixed wording for
three existing protected portal reads. The new default-off interpretation path
connects natural questions to next class, upcoming unsubmitted work and exact
outstanding fees. It does not add new data access or domain mutations.

- `apps/api/Controllers/PortalController.PentaQuestion.cs`: authenticated no-store
  readiness and interpretation endpoints. Current stored actor/tenant/role/profile
  authority and mandatory audit are checked before and after inference. No SQL
  transaction is held during model I/O. Existing `PortalController.Penta.cs`
  learner resolution/read permissions remain authoritative on every retrieval.
- `apps/api/Intelligence/Penta/PentaPortalQuestionPlanner.cs`: bounded closed
  `academy-portal-question.v1` transport, correlation/runtime/source/prompt checks,
  private loopback only, no redirect/proxy/retry, and independent literal-name and
  previous-reference validation. Testing and all explicit feature flags required.
- Mini `portal_question.py`: the private model first extracts a literal learner reference; Core validates it
  and substitutes a neutral name marker only in the subsequent feature-inventory
  input. The original question/name remain intact for final and host validation.
  The model then inventories all read needs and unsupported effects. Separate closed
  schemas, correlated replies, 256/192-token caps and the existing inference lease.
  Core deterministically prioritizes unsupported effects and clarifies multiple reads from that inventory. No host
  record list, IDs, roles, permissions, results or financial calculations enter
  this interpreter. Current user text and a prior read-kind hint are the inputs.
- `portal-conversation.tsx` and `penta-portal-question.ts`: natural composer,
  bounded in-memory prior-turn summaries, current permitted learner choices,
  no automatic single-learner fallback for an unresolved previous reference,
  explicit access/unavailable messages and original protected GETs. No silent
  phrase-parser fallback on inference failure. Explicitly guided mode remains
  when the feature is disabled. Session changes clear all local conversation state.

Guardian academic/finance flags, Student self-scope and tenant isolation are still
host-enforced. Literal names are hints for permitted resolution, never IDs or
authority. Model failure cannot become another learner's answer or a saved action.

## Source-bound checks

Academy parent `c065c984a561c6945c89d92351753865c9bab3ed`; Mini parent
`908aa7579d552758ac7807a1d26f9389cf69d5da`; published tested Mini
`fa13b30bfaa1447b2ef47fcbca07a87223d1c673`. Accepted API artifact
`b7e6236280e2930fb4dcffcccbd61f2c2ae855f18941a2733c9a4cd3f4dffe67`;
native harness `44d0c425be0661de1c58faac36ed82e4ed4e52e98f17df03d02efb942664a802`.

| Check | Result and evidence |
| --- | --- |
| API/test/harness builds | PASS, zero warnings/errors, isolated cached .NET 10.0.16. |
| Full API suite | 2993/2993 PASS, zero skipped; `a0fdce698670461a9a2e65296d5f2af4`. |
| Native protected portal integration | 32 PASS, actual Identity/disposable SQL; `f04cbbf651604914b303c7b9e6afb8f3`, SQL `76339c593750470390eacca8c33e86a5`. Scripted interpretation, not model-quality evidence. |
| Core/query/task regression | 812 PASS, one existing Starlette deprecation warning; `cec6eda015f540e5bc04d0290d23237f`. No inference or network. |
| Client regressions | 148 PASS, zero skipped, including portal shape/scope/exact-money and existing task/query clients. |
| Current frontend export/typecheck | PASS, isolated `d131-web`; no new dependencies/downloads. |
| CI YAML/native gate | PASS locally; existing workflow now requires all32 protected portal checks. |
| Actual cached4B/Core/Identity/API/SQL/React | 15/15 browser +8/8 native PASS; `845d6b9144864a35a3f3a7d1e4f6c2bf`, actual SQL `26064af877f6492fa2d56f06e709298d`. |

Native checks include anonymous/admin/teacher refusal before inference, malformed
authority/previous-kind requests, no database transaction across model calls,
current linked learners excluding hidden/foreign records, all three actual reads,
USD450.00 after adjustment/reconciliation, unlinked/foreign/sibling denial,
guardian finance/academic/link revocation, stamp/active/tenant/profile/membership
changes during inference, mandatory requested/interpreted audit faults, unavailable
or malformed proposals, default-off behaviour and unchanged ledger/enrollment rows.
Actual86 application and7 Identity migrations and marker-bound cleanup passed.

## Accepted live source and outcomes

Cached Qwen3.5-4B Q4_K_M, native sm75 worker and existing Core image; no changed
weights, downloads or external inference. Limits retained:5GiB admission/768MiB
safety,3750MiB VRAM admission/128MiB safety,8192 context,4GiB model/256MiB Core,
900seconds/32MiB evidence. Twenty-two actual completions across11 interpreted
requests independently match closed schemas, prompt/schema digests and literal
name ownership. Model inputs/schemas contain no transport request IDs; the service
attaches the actual public correlation and Academy Desk checks it independently.
Module `9594106961460d367b83df1d5d179bc5a1b4544ac69bc5089224ed88d0a96768`;
prompt `de5fb369f2bb80c73cc3ed72fa0a01fa617cc232286cf3d94182229f8aed8917`.

Student schedule/work, unknown explicit learner and unresolved follow-up, multiple
read clarification, unsupported destructive/security request, independent Guardian
login, named lesson, same-learner exactUSD450.00 follow-up, sibling work, denied
finance retrieval, learner disambiguation and explicit selection all pass. Existing
light/dark mobile and desktop views render without horizontal overflow. A genuine
Core stop produces503 with a clear message and reachable Manual portal. No request
interception supplied data or repaired replies.

The8 native postconditions verify all15 browser outcomes, unchanged learner/link/
enrollment/class/work rows and the checked monetary snapshot,12 requested versus11 interpreted audits, one
permitted finance read, two due-work reads, no action drafts/fabricated durable
turns, and exact-byte native-witness acknowledgement. All original seven containers,
source files/exports and cached artifacts remain unchanged; only owned SQL/model/
Core/network resources were removed. Host credentials/DP keys remain private.

## Retained failures and interruption

- Initial API test fixture returned text/plain, correctly rejected by the transport.
  Fixed the fixture's JSON content type and added an explicit bad-content-type case;
  the subsequent complete2990-test suite passed. No production validator relaxed.
- Two native wrapper runs completed the31 underlying checks but their new summary
  did not match the expected count/output filter. Added a strict31-check invariant
  and existing `PASS:` output convention. The corrected wrapper passed fresh.
- Live `3c42e331415e44b287da57ebedacf6bc`: tutor-meeting wording over-clarified;
  no records opened. General domain definitions repaired that question.
- Live `21a8e95859c944fc80b69562bd5975b4`: interrupted by host restart, no completed
  model outcomes. Original result bytes retained. Explicit PID/boot/label inspection
  proved the old process gone; only its two stopped owned containers/network and
  exact stale lease were recovered. Original seven-container inventory preserved.
- Live `ad6752e2438c4fa8acb3c16f5a990951`: tutor read passed, due-work wording still
  over-clarified. Split need selection from argument extraction; no regex fallback.
- Live `ba741008b1634b79ab6ed36661720e7a`: schedule/work/unknown learner/multiple
  reads passed; multiple unsupported changes were classified clarify instead of
  unavailable. Made unsupported-effect precedence explicit in the model instruction.

- Live `52f94fe47cf44d34a11532ad3e6b626f`: the categorical selection omitted a
  second requested read. Replaced whole-request categorization with an all-needs
  inventory; Core independently applies unsupported/multiple-read policy.
- Inspection also found that an unresolved same-learner follow-up could default
  to the sole linked learner. Added an explicit required-selection guard, unit
  regression and a new live browser case; never infer that learner from list size.

- Later `3e9695bb0fd84a07a0f66a1bf1a57d03` / `1b1d181cb2494a369352dbb78e12c69d`
  labelled a fee lookup for the synthetic name Hidden Penta Learner unavailable;
  `6853b947bdb3405ca50791b1ba5b5744` again over-clarified implicit work wording.
  Definition/few-shot-only changes were insufficient. Reference extraction now
  precedes feature interpretation, isolating verified person-name data rather
  than allowing words inside the name to decide feature availability.
- `c0660367adcf41f3a29c5ab48e132148` stopped before model loading at the unchanged
  final5GiB guard. The wrapper now releases its own disposable verification
  buffers/clean caches before rechecking that same guard; no limit lowered.

- `adde26e9ae774049af881a17ff7e695d` preserved the read need but omitted the
  literal unknown learner. Added conservative terminal `for <Capitalized Name>`
  field grounding, constrained generation and independent Core/host omission checks.
  This is literal reference validation, not intent routing or a model-reply repair.
  The new actual-SQL case proves a null model name is withheld, never another record.

- `09d55dfde15a4557ba49fc061ed6718e` passed the four initial real reads but
  stopped on a strict locator matching both history and current status. Scoped
  the selector to current status; expected results/data assertions unchanged.
- `178fbc5dc0934eb3b5cdddd9bf4da219` classified the same unknown-name question
  differently. Compared both actual traces: source, instructions and semantic
  request/schema matched after removing transport UUID. Correlation now stays
  in the service/host, not model prompts or generated schemas. A regression proves
  different public request IDs produce identical model calls and correctly
  distinct public reply IDs. This identifies avoidable orchestration noise; it
  does not establish UUID as the sole cause or qualify the model generally.

These failures remain failures. The original14 browser cases are retained and an unresolved-reference follow-up
regression is added, giving15. This is development acceptance after these repairs,
not independent held-out model qualification.
Raw synthetic completions, credentials, DP keys, screenshots and failed evidence
remain private/local. No expected responses, permissions or assertions were weakened.

## Qualification and next scope

This finite three-read Student/Guardian path is not all ERP functions, all five
roles, a durable portal transcript, saved-action recovery, multi-tool portal
execution, autonomous write approval or the measured90% eligible-outcome target.
D130 administration9-write/payment/class/intake evidence retains its own exact
source; it is not silently relabelled as a current model rerun.

Continue the existing sixteen-family outcome ledger, natural Teacher attendance
and permitted Teacher reads, Platform scoped paths, broader corrections/mixed
goals/multilingual evaluation, shared recovery and PENTA-five/Brain/capacity work.
BUG-AI-0001 and the original six critical chains remain OPEN. Mini/Plus/Pro remain
production-unqualified; Ultra deferred. Physical-device, staging, migration,
backup/restore/rollback, security and full-CI gates still apply.

Owner/Actions-admin must securely supply read-only private Core Contents access
through `PENTA_SOURCE_READ_TOKEN`; no broader-token substitution or skipped job.
Original missing Mini archives/Windows inputs must be recovered genuinely, with
original bytes/hashes. Latest exact publication/CI results are recorded separately.

No main merge, Azure, paid compute, external inference, downloads, model/tier
promotion or production data changes. Source, evidence, original archives/models
and unrelated uncommitted work preserved. **Sol High next.**
