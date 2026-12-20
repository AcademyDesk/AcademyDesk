# D126 — whole-conversation assessment and orchestration repair

Desktop sole owner; Sol High. Base Academy
`41b53cd40fa9c950f5b8d49e7c0bdc52d74bd981`, Mini
`43a361155410dd60552ad7673f049f9d22879c00`; fetched tips matched before work.
Preserved all worktrees, unrelated untracked source, model artifacts, private
QA evidence and the original seven stopped containers. No main merge, Azure,
paid/external inference, downloads, production data or default/tier promotion.

## What full conversational acceptance means

The owner's requirement covers the existing sixteen outcome families and all
five role contexts. Every request needs a truthful, useful outcome: grounded
answer, permitted action, relevant clarification, unavailable/restricted
explanation, cancellation/correction or recoverable outage. Feature-specific
happy paths alone do not prove this. This extends D118 and the existing enterprise
program; it does not restart the audit or replace accepted domain services.

[Acceptance contract](../../docs/PENTA_CONVERSATION_ACCEPTANCE.md) distinguishes
model interpretation, protected host effects and complete user outcomes. Role
labels in a test file never confer authority. A safe refusal is not a completed
feature. Exposed development cases are regressions, not fresh held-out tests.

## Confirmed integration gaps

- `apps/web/src/components/penta/academy-conversation.tsx` still uses separate
  Ask academy and Plan & act drivers. The latter defaults on when operations are
  connected. Mini's task endpoint returns unsupported for read intent. A user
  should not have to know which driver to choose; one composer/transcript and
  capability-aware route/context contract remain unfinished.
- `portal-conversation.tsx` uses narrower guided `portalPrompt` parsing. This is
  not arbitrary Mini conversation for Teacher, Student/Guardian or Platform.
- Nine declared write tools and six chat execution connections do not cover the
  product. Class create/reschedule and payment are the next three connections,
  not the whole remaining application. Existing reads/guided/domain services
  must be linked rather than rebuilt.
- Host clarification was creation-biased, ambiguous plan replies repeated missing
  fields, and unsupported replies suggested everything was merely unconnected.
- Real model runs exposed incorrect mode classification, invented business effects,
  conversation controls/negation treated as goals and an unclear referent treated
  as an unavailable operation. These are orchestration findings, not proof that
  changing model size alone solves the product.

## Changes

**Host:** `PentaTaskDialogue.cs` now asks which record/task/outcome is meant,
identifies unfinished tasks by original number/friendly action, protects completed
work, and distinguishes enrollment update/transfer questions. Unsupported replies
state nothing executed, preserve drafts and offer only Manual actions the account
permits. No permission, transaction, field schema, domain or frontend change.

**Mini opt-in quoted extractor:** an initial catalog-blind 96-token mode stage
separates read/write/status/cancel/clarify. For a new write, every source clause
receives one closed kind: action, excluded, control, detail or unclear. Only exact
positively requested source clauses reach tool matching; the original request
remains available for shared verbs/references. Missing tools cannot be replaced
by unrelated supported actions. Unclear outcome/kind of record asks a question;
a clear entity/action with missing fields continues normal detail collection.
Every clause is accounted for; more than five actions refuses the whole request.
Ordered repeated clauses and long source text are retained without clipping or
deduplication. Sentence/English-conjunction segmentation is lexical evidence,
not a keyword intent router. It does not claim multilingual qualification.

Mode/tool/field validation rejects malformed or extra authority fields. No automatic
IDs/defaults, output repair, retry substitution, domain dispatch or permissions.
Existing task wire and 115-second plan/FIFO/native-lease/context/resource limits
remain. Literal extraction/evaluation remain default-off outside isolated QA.
Task-only reads still return unsupported: D126-10 passing this decision does not
complete teacher read or repair the unified conversation gap.

**QA/CI:** a 34-case development corpus covers all 16 existing families and five
roles. Ten baseline cases run model-only; 24 remain explicit backlog and all 34
have endToEndAccepted=false. Six stdlib evaluator-integrity tests prevent wrong
entity/extra action/fabricated fields/foreign request/no-action mutation acceptance.
Existing ordinary CI validates the corpus/evaluator and builds the model-free
snapshot tool; no cloud model job or skipped required gate was introduced.

The source-only snapshot reads static metadata from a hash-verified API DLL.
No host, Identity, credentials, SQL, Blob or inference. It refuses wrong hash,
nonempty output and oversized output. It exports 468 declared controller rows:
169 AI infrastructure, one sample, one public-verification and 297 remaining
product/account route candidates. Nine have draft-catalog bindings; 288 are
unbound in this catalog. This is neither a complete endpoint audit nor the
business-outcome denominator; existing read/guided adapters may already exist.
It excludes framework/minimal/inherited routes. Old fba69dd4 and current8312cd9f
artifacts export identical task descriptors; private snapshots stay local.

## Current source-bound verification

- Host/test build: zero warnings/errors. 147 affected PentaTask tests PASS, no
  skips (prior141 plus six real clarification/state/permission-message cases).
  Packet `f79d1b8f4b4b4a7da9f549bd1903422a`; current API SHA256
  `8312cd9f83660572e3e2bb9188a6ba04da2382d1109e5cdaf53b470a0737f877`.
  Source-only build excludes and preserves unrelated untracked read-contract DTO.
- Core: 224 focused tests PASS, one existing deprecation warning, packet
  `957751187cee4c86b4c96cfa9e6fcf9f`. Original204 assertions retained; fixtures add
  actual mode/clause stages. New closed-shape, authority, source, negation/control,
  repeated/long clause and unclear-object cases are validation tests, not fluency proof.
  Current dialogue raw SHA256
  `d5fee4a22b891af1476ccbf71a6ad392c50c5875b23c28aaf7003e5f141c57a0`.
- Evaluator: 6/6 tests; corpus validates 34 cases/16 families/5 roles/10 baseline,
  zero new accepted end-to-end outcomes. Snapshot builds clean without downloads.
- D125's full2919 API/50 native lifecycle SQL/five mixed races and actual
  12browser/12native lifecycle plus13browser/13native intake retain their fba69dd4
  API and old Core e2db435b identities. They are not relabeled as current-source
  reruns. D126 changes messages/planning, not domain/SQL or frontend services.

### Retained real-model failures

All use the unchanged ten baseline prompts/expectations, no domain writes.
First failures and original source/owned cleanup are retained under ignored
`.build-check/d126-breadth/` rather than committed as raw evidence.

| Packet prefix | Passed before stop | Finding |
| --- | --- | --- |
| 429a9ec6 | 0/10 | Vague assistance incorrectly classified as saved status. |
| 41f6e084 | 2/10 | Clear unavailable attendance action became generic clarification. |
| 2e2b77a6 | 2/10 | Same finding after initial prompt-only repair. |
| 8120350a | 7/10 | Student plus password-email request rewritten as student plus unrequested enrollment. No dispatch. |
| fe678825 | 2/10 | Strict source guard rejected smart-apostrophe normalization, HTTP503 before routing. |
| 33a7e35f | 6/10 | Asking for missing information became an extra domain goal. |
| 07decc48 | 5/10 | Explicitly negated learner/batch clause selected as a goal. |
| 7a601c07 | 8/10 | Unexplained Move that one returned unavailable instead of clarify; final case unrun. |

Original early probe versions called every not-passed ID unrun, including the
active failure. Those files remain untouched. Current attempted/failedCase/unrun
fields distinguish failed attempts from later unrun cases; expectations unchanged.
A pre-model setup attempt stopped because Docker was not running. Started the
existing per-user engine hidden without restart/pruning/container/data changes.
Windows PowerShell blocked a build script; existing bundled pwsh completed it
without changing policy. No resource guard was lowered.

### Final current native results

- Breadth `fb60e6c68aea431baeacbaa5c332ff28`: FAILED after eight of ten passed.
  D126-09 remains unsupported rather than clarify even with the new unclear kind;
  genuine model completions were mode=write, c1=action, goal_1=unsupported.
  D126-10 is unrun, as are the other24 backlog cases. No expectation was relaxed.
  This needs D127 context/referent work, not a claim of whole conversation success.
- Unchanged original graph `6bbbd7028f194f00be658f439d598b06`: 3/3 PASS on current
  source: exact student/batch/dependent enrollment, batch-only unfinished correction
  with completed student retained, then progress without another write. Model-only,
  not new protected API/SQL/UI acceptance or acceptance of the failed breadth case.
- Both use five-module source bundle
  `767cd2dc7b9d5983bf64a91be49b13b3e803f21dda2282ef8d332e4822f61a1b`.
  Source/corpus/probe/original-container inventories unchanged; no cleanup errors,
  owned model/Core/network removed. No model/default/tier activation left running.
- Independent offline cached jsonschema validation: all30 actual schemas/hashes/
  replies valid (23 breadth,7 graph), exact recorded field ownership and first8
  clause/tool decisions checked. Packet `f9a742ddad0c479ea225549f15a94d4d`.
  Valid JSON does NOT override the known ninth-case semantic failure. New accepted
  end-to-end outcomes:0. No customer data, SQL or host dispatch in these runs.
- JS runner syntax, corpus/evaluator6 checks and existing two-job YAML parse PASS.
  Original first failures and raw completion witnesses remain private/local.

## CI and remaining gates

D125 Academy exact [50523057282](https://github.com/AcademyDesk/AcademyDesk/actions/runs/50523057282):
ordinary job SUCCESS; required paired job FAILED for missing read-only private
source credential. Paired pin still tests the older bridge, not this extractor.
Mini exact [50522985075](https://github.com/AcademyDesk/PentaMini/actions/runs/50522985075):
2376 passed/13 failed/63 errors/1 skipped/one warning/five subtests; all76 failure
or error IDs match the preceding run. Missing original private/Windows archives
remain unresolved. No archive fabrication, assertion skip or credential reuse.
New publication/CI observation must retain this distinction.

Next is [D127 one capability-aware conversation](../HANDOFF/D127_UNIFIED_CONVERSATION_ENTRY_2026-12-20.md),
then the three existing class/payment connections and the remaining sixteen-family,
all-role, held-out, mixed query/task, PENTA-five/Brain/capacity scope. Original six
critical chains and BUG-AI-0001 stay OPEN, as do private CI/device/staging/migration/
backup/restore/rollback/pre-Azure gates. Mini/Plus/Pro production-unqualified,
Ultra deferred,90% unmeasured. Sol High next; no production readiness claim.

## Publication pins

Mini candidate published to existing feature branch at
`46f546b774e6fb432dc8dd0f78d694209124b74f`:
[Mini source](https://github.com/AcademyDesk/PentaMini/commit/46f546b774e6fb432dc8dd0f78d694209124b74f).
Academy D126 is the commit carrying this report; exact publication/CI observation
is retained in ignored source-bound local verification output. No main/Azure change.
