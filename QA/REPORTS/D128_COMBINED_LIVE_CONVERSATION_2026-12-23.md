# D128 — combined live conversation acceptance

Date: 23 December 2026. Desktop sole owner; Sol High. Administration evaluation
only; BUG-AI-0001 and the original six critical chains remain OPEN.

## Source and scope

Academy parent a7b636f21792795de464e1ff079931b6d1f7e9c9 on
codex/penta-host-integration-20261030. API artifact
b4893a9d0cf8a53af2672084ca8fa2973a839ead14cbfc364ceb4e0c42b5eb3a.
Application/web source unchanged in this batch; existing .build-check/d127-web/out
export retained. API/test/harness builds passed with zero warnings/errors.
Mini parent 90dd19012659db068c32ddfc5224bf99c548945a; candidate publication
3765d0d93e6c7ad94df009baba2a8da52ad0a529 on codex/academy-conversation-core-20261123.

Current tested fingerprints:

- academy_query.py: 5b7e429e376403aac9f396a0194bcf67aceba6191d6820a3da9e63289076af33
- route: 25a56c0dd5f573e79c68fedff5c0fefdeea118da90a67094e9066ee44b6815eb
- task endpoint combined source: 67acca1439dd2c2d8cae5dcc25e12afd9fe9d54808976a884454f66400f27cca
- query endpoint combined source: 9114a29259c9dac7c8e5e5f424a65d697ecded50fe2a0c7187b6e1f08d54af54

Actual cached Qwen3.5-4B Q4_K_M via existing native SM75 runtime; no model swap,
training or permanent activation. Runtime/weight/profile hashes, source snapshots,
raw completions and failed evidence remain private under .build-check.

## Reproductions and causes

1. 041467fb7a1e4c2aa549a50f12f4021e FAILED after login. Faculty correctly selected
   the teacher tool, but generated filters=[] despite explicit active. Final source
   validation rejected it before retrieval. academy_query.required_criteria's broad
   ambiguity guard treated a directory subject as a possible record identity.
2. 0442d9ea49424db5b5a3d48badd73a60 FAILED after teacher lookup. Only Piano, please
   was classified context and never reached the existing query-refinement engine.
   conversation_routing now explicitly classifies read_refinement, usable only
   with a current read lane/context. It does not select an entity from draft names.
3. e36a3abbf0554befac775cbd2e02614f FAILED after teacher refinement. The correct
   student-fees tool/name was selected, but outstanding balance was labelled Clear.
   Source validation rejected the contradiction. A named suffix had prevented the
   generation grammar from requiring the otherwise unambiguous Pending criterion.

The revised schema uses existing canonical source rules after model/tool selection:
plural directory modifiers and criteria preceding an explicit for/of-record suffix.
Identity suffix words cannot create a criterion. Quoted/named ambiguity, negation,
edits/conflicting categories, literal evidence, final validation, tools and host
permissions remain independent. No post-generation predicate repair, test-specific
name exception, new permission or finance calculation was introduced. Wire contracts
are unchanged; internal prompt profile advances to required-criteria-predicate-list.v8.

Runtime source modules are byte-pinned in .gitattributes. task_extraction.py has only
line-ending preservation to match the tested bytes; its logic is unchanged. Exact
staged runtime bytes are checked against the accepted packet before publication.

## Current accepted evidence

- d4e029381a5b42229114b70fb5d5de7a: **20/20 real browser + 17/17 native SQL PASS**.
  One authenticated conversation: active faculty, Piano refinement, Riya Menon's
  exact reconciled INR 2250.00, unknown reference, transfer clarification with no
  invented IDs, cancellation, new student/batch/enrollment with missing fields,
  read interleaving without draft changes, DOB/course selection, separate explicit
  approvals, actual commits/receipts, unfinished-only correction, discarded real
  successful batch reply recovered by GET, final enrollment linked to both new
  records, saved status, reload without redispatch, dark/light/mobile and Core-down
  explicit error plus real Manual onboarding. Original thirteen intake assertions
  and native invariants remain; no fake model/data/Identity or weakened gold.
- Disposable SQL run 173ac62b40824bd7bd519139985c7131: actual application86 and
  Identity7 migrations, scoped runtime login, expected attributed audits, exact
  encrypted transcript/receipts and unchanged financial rows/totals. Owned database,
  login and container removed. Negative mismatched-owner cleanup refusal passed.
- Core/query focused suite 46c182ef38ea48988493a8b067279abf: **742 PASS**, one existing
  Starlette deprecation warning. Earlier repair suites595/606/617 retained.
- Independent schema/hash check ad6adaafe1404cd090243c41e734f213: **43/43 completions**,
  53 source snapshots and native witness verified. Completion SHA256
  ea16d7f6b9d58d9dfe432a19032a877700e79ef405d663bf99897552b7d66636;
  native witness SHA256 1f7920536ce6b3f793629f97078b2af8392019aa9b26b51524d34ae9ade2ecba.
  Three failed packets' additional16 completions independently schema/hash validate;
  their semantic failures remain failures. Schema validity alone is not acceptance.
- All four runs: source/export unchanged during execution, original seven stopped
  containers preserved exactly, owned cleanup clean. RAM/VRAM/time/disk/first-failure
  guards retained. No downloads, production data, Azure or external inference.

D127's156 API/112 client/17 SQL/7 synthetic-browser and prior full API counts remain
historical with their own source identities. They are not relabelled as D128 reruns.
Current runtime uses the unchanged production source and newly built QA artifact.

## CI and remaining blockers

D127 exact Academy run51393863038: ordinary job SUCCESS; required paired job FAILED
at private Core source access. Owner must securely configure read-only Contents
PENTA_SOURCE_READ_TOKEN for private AcademyDesk/PentaMini in Academy Actions.
No token is printed, committed or replaced with a broader credential; job not skipped.
D127 exact Mini run51393690420:2421 passed,13 failed,63 errors,1 skipped,5 subtests,
1 warning. Compared failure/error IDs to D125: the same76 IDs, no new IDs. Genuine
original archive/source recovery remains required; no fabricated hashes or assertion
changes. New D128 exact-SHA CI must be observed separately after publication.

Still open: held-out/multilingual/typo/mixed-order/topic-expiry/approval boundaries;
class create/reschedule/exact-money-payment conversation connections; Teacher,
Student/Guardian and Platform unified capabilities; sixteen domain families and
PENTA-five/Brain/capacity qualification. Keep BUG-DATA-0001/0002/0003/0010,
BUG-SEC-0001, BUG-AUTH-REVOCATION-001 and BUG-AI-0001 OPEN until their own remaining
native/security/physical-device/staging/restore/rollback acceptance passes.
No whole-app or90% claim; Mini/Plus/Pro unqualified, Ultra deferred. Main unchanged;
no Azure deployment or paid provisioning. Sol High continues integration/security.
