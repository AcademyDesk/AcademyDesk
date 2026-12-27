# D132 — conversational Teacher attendance intake — 27 December 2026

Status: bounded Teacher attendance implementation and actual-model/browser
acceptance passed. This report must not be read as release or
tier qualification. Desktop sole owner; Sol High.

## Scope and authority

Natural Teacher attendance intake collects a class/batch, one learner, Present or
Absent and an optional note. Missing details, name/status corrections, explicit
note removal and cancellation of unsaved intake precede the existing protected
review/confirmation. The model proposes literal fields; it never selects record
IDs or saves attendance. The Teacher explicitly chooses the real assigned class
and time; current active enrollment resolves the learner. Unknown/non-unique
names require correction/selection and cannot fall back to an unrelated learner.
An unresolved name is reflected in the next model hint, even if typed previously.

Core contract: `academy-attendance-question.v1`, private
`/v1/teacher-attendance/interpret`; separately default-off. Model input contains
current text and a missing-field hint for name/time extraction, followed by
current text plus validated literal name quotes for effect interpretation. The
name hint cannot narrow effect extraction; 256+768 reply tokens, no retries.
Public correlation/contract, roles,
tenant/record IDs and retrieved records are excluded from model prompts/schema.
The host independently checks current identity/tenant/Teacher profile/role/stamp,
closed fields, literal quotes, supported marks, negation and explicit-note
preservation. A missing mark never defaults to Present. Interpretation has
mandatory audits before/after inference and no SQL transaction spans model I/O.

Existing assigned-class/roster, review digest, explicit confirmation, atomic
mark/InApp notice/audit and receipt/replay/GET-recovery rules remain. New protected
bodies freeze readable class/learner labels. Old encrypted bodies are still
readable and obtain labels only inside the current authorized scope, without
changing their confirmation digest. Conversation/host adapters remain
Testing-only/default-off. Transient intake is not a durable chat transcript. This is the bounded attendance
conversation in the Teacher PENTA view, not yet one all-feature Teacher chat.

Main source: PentaAttendanceQuestionPlanner.cs,
PentaTeacherAttendanceQuestionWorkflow.cs, PentaOnboardingController.AttendanceQuestion.cs,
penta-attendance-question.ts, teacher-attendance-intake.tsx and existing protected
Teacher attendance workflow/client. Mini attendance_question.py and the gated
academy_tasks_api.py route implement the paired proposal contract.

## Current evidence

| Check | Result | Private source-bound record |
| --- | --- | --- |
| API and harness builds | PASS, zero warnings/errors | .build-check/d132-*build.log and compile proof |
| API suite | 3036 PASS, no skips | d132-tests-60072260ba184ab289b052bd6c5ad780 |
| Intake/security real Identity+SQL | 40 PASS | d132-native/9fe0444ce04a44f4959a653d3e3251b7; SQL14614a4b7bdf420d977f91638c1cfe9f |
| Original Manual+Teacher attendance SQL | 16+34 PASS | d132-attendance-original/5fa23ce499b74d458ec1b003d93d7714; SQLd46fea931ac245d892079583ee4324b4 |
| Actual Manual TSX handler tests | 24 PASS; ten payloads | d132-attendance-notes-ui-result.json; historical SQL input byte-equivalent, original evidence preserved |
| Affected client tests | 140 PASS; latest missing-field hint covered by 19 attendance checks | d132-client-final.log; d132-intake-final.log |
| Focused model-free Core regressions | 853 PASS, one upstream deprecation warning | d132-mini-linux/fc91314116b741289feabfebef133fba |
| Isolated frontend export/static segments/types | PASS, source unchanged | d132-web-result.json |
| Actual cached4B/Core/Identity/API/SQL/React | 17 browser +9 native PASS;18 completions independently checked | d132-attendance-live/7cad9fb734834d9b9e346ea41bdbbbc5; SQL184d58e3bb3d46c1921962000846bd39 |

The 40 checks include denied roles/authority injection, missing/oversized input,
no writes during intake, negation/note/unknown-name rejection, seven authority
changes during inference, mandatory-audit rollback, default-off and provider-down,
assigned/current roster, new/legacy labelled review, confirmation intent,
discarded-reply GET recovery, replay and exactly one mark/notice/save audit.
The original50 checks preceded only later edits to the new interpretation
validator/prompts; unchanged Manual/save/receipt source retains that evidence.
The original 34 Teacher checks retain simultaneous confirmation, later Manual
edit, enrollment/assignment withdrawal, audit rollback and independent Manual
save/read checks. Physical-device acceptance is not inferred from these tests.

API SHA256: 26b0ae8f0fe1a2cdfb5a419405718cad78695e93f748d850fb870940f04b2743.
Harness SHA256: c524e8af90866e2e802ad47e4b55fce80018c8f44230a4f5e2b9f0493ac42722.

Actual accepted packet:7cad9fb734834d9b9e346ea41bdbbbc5. Core source
b7f4a8690496bf098248adffe40854a9b8d09512acf3b7b11449d6137afe4dd5;
prompt64c92fbf7f7ac04cd6c261ed533a692bf59e8d8ec9089d0fba1aa87aea8f37ed.
Nine real model-interpreted questions used18 completions; the tenth request was a
genuine Core outage. Offline independent validation checked every original system
prompt, closed schema, budget, literal field and name-hint/effect separation.
Browser verification included both themes/mobile, readable prepared review reload,
discarded real201 confirmation and GET-only exact receipt recovery. Native SQL
verified one Absent mark with Train delay., one queued InApp notice, one save
audit and unchanged exact ledger values. Source/export/original inventory remained
unchanged; all owned model/Core/SQL/network/browser processes were cleaned.
17browser checks are not17 business workflows: this is one bounded Teacher mark.
These iteratively tuned development examples are not independent held-out model
qualification. No model/tier/default promotion follows from this result.

To reproduce this exact Desktop packet with its cached D: inputs/build artifacts:
`node --expose-gc QA/tools/penta-attendance-question-live-local.cjs`.
It is bounded and automatically tears down; it does not leave an owner demo or
publish passwords. Other source/artifacts require a fresh source-bound packet,
not bypassing its artifact or resource guards.

## Retained failures and corrections

- Initial client recovery assertion missed the new readiness GET. The replacement
  asserts every exact recovery URL and method; GET-only recovery is retained.
- An initial harness compilation used the derived factory in helpers requiring
  QaApiFactory; corrected test ownership/type and nullable warning.
- Native run1afa7b11c2424dfa81c77767561c56ff reached28 checks then failed400 at
  review: test JSON defaults camelcased typed field keys. Corrected harness
  serialization to preserve the established tool field contract; no production
  write contract or expected status was relaxed.
- API run8e79313c91494373b8ab13daf2e7a871 stopped at the512MiB RAM safety guard.
  A low-memory original SQL admission also did not run. Cache release and an
  isolated rerun passed under the unchanged resource/time bounds; evidence retained.
- Actual packet a7fa804faf4c4a56896ef4cdf4ca1208: model returned clarify for a clear
  partial attendance intake. Separated missing fields from ambiguous intent and
  added complete extraction examples; fields now precede the final kind decision.
- Actual packet19b95f47bccb40699e25e5bd5067d43b passed partial intake/unknown learner,
  then included a correction marker in the learner name. Clarified correction
  instructions/pronouns versus literal name data using different example names.
  There is no reply repair, regex replacement of generated names, weakened test
  expectation or silent fallback. Failed packets retain failed status.
- Actual packet c67470f75f674529943af8622ebd1673 omitted an explicit absent mark
  while answering the learner-name hint. The final architecture separates literal
  name/time extraction from attendance/effect interpretation, isolating the hint
  from the effect stage. Two closed proposals are validated and assembled; a
  non-intake decision carries no name/selection arguments. This is not a retry
  or postprocessing of a failed generated name/status. One model-free collection
  attempt caught indentation in the updated test adapter; fixed and850 tests pass.

- Actual packet f55e1ca85e29431bae6ba291e9312fa7 stopped503 after verified name
  extraction because512 is not an admitted provider budget. The existing guard
  was retained. Final stages use supported256/768 per-call limits (maximum1024
  combined, unchanged8192 context and RAM/VRAM/deadline bounds). A real
  TaskInferenceProvider/HTTP/lease regression now covers both stages;851 pass.

- Actual packet3d866869be04464c8256a32d4810e302 correctly resolved unknown/name
  correction and a negated mark with its note, then dropped explicit note removal
  while changing the mark. Defined null/keep versus explicit-clear semantics and
  a combined correction example. Core, host and client now independently reject
  omitted supported marks/removals outside name/note data. New native40, Core853,
  client139 and builds/types pass; latest full API3036 passes; final model acceptance is recorded above.

- Actual packet9b6c0eb4e376400cbbc4401346866894 passed the note-clear correction
  then withheld a collective request503 instead of explaining unavailable. Put
  collective/unsupported/cancel scope ahead of partial detail extraction, with
  the effect decision first in its closed schema. No backend rule was weakened.
- Actual packet7ad96016dc5d4ba69d9cf2786b107c17 passed scope/cancel but treated a
  learner-in-class fragment as the entire bare batch-name answer. Clarified that
  relationship fragments override the hint, using a different-name example.
  All17 original browser checks remain unchanged.

Raw synthetic completions, screenshots, original evidence, credentials and DP keys
remain private/local. Owned disposable resources are removed after each packet;
all seven original stopped containers and unrelated local work are preserved.

## Remaining release work

Continue the existing sixteen-family outcome ledger: broader Teacher reads and
Platform conversations, further domain/role connections, durable shared context,
mixed goals/multiple learners, independent held-out/language/typo qualification,
PENTA-five/Brain/capacity work and original native/device/staging/recovery gates.
D130/D131 accepted model results retain their own source; they are not current
combined-source model reruns. This bounded one-mark flow is not100% AI coverage or
the measured90% eligible end-to-end outcome target.

BUG-AI-0001 and six original critical chains remain OPEN. Mini/Plus/Pro remain
production-unqualified; Ultra deferred. Current exact full/paired CI still needs
verification. The owner/Actions-admin must securely configure read-only private
Core Contents access via PENTA_SOURCE_READ_TOKEN; never substitute a broader
credential or skip the job. Original missing archives/Windows inputs require
genuine recovery of original bytes/hashes, not fabricated evidence.

No main merge, Azure, paid compute, external inference, downloads, training,
production data changes or model/tier/default promotion. Sol High continues.

Published tested Mini: `67c1ecacf827b9a4a7f994477375bdaa98ec82f2` on `codex/academy-conversation-core-20261123`.
The Academy feature commit carrying this report records its exact source checkpoint.
