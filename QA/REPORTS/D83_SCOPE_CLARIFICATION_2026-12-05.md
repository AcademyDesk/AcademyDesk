# D83 — explicit scope and retained clarification, 5 December 2026

Candidate source: Academy base 3b4599b, Mini fc50fdcef3053ebf74e371e2f3465dff00843fdf.
Continues the existing enterprise program. No unrelated work overwritten.

## Changes

The internal action catalog now names criteria-only calendar/attendance queries
explicitly and gives each action an intent description. Complete role IDs such
as teacher_only avoid a no-role action being a string prefix of role actions.
All role combinations use the same generator; no name/date wording exception,
keyword-selected tool, response rewriting or extra inference stage is added.
Required role changes and off-role rejection remain in schema and compiler.
Public academy-query.v1, current permissions and two-stage budgets are unchanged.

The Academy host also retains a bounded unresolved question and compatible
criteria in its existing actor/tenant/session-protected state. Record IDs are
discarded. A literal role answer resumes that one question through the normal
planner; fresh prompts start new tasks. Expiry is at most15minutes and never
extends on clarification or outage. Success/refusal clears the goal. Overlarge
or malformed continuations are not stored. This is bounded role clarification,
not unrestricted persistent memory or delivered compound task execution.

Host reauthorization, current tools, domain services, audit transaction and
receipt recovery remain authoritative. Pending text is not a permission source
and is not projected as a new public field. Original submitted text stays in
the receipt and idempotency digest. Legacy encrypted state still deserializes;
public query/receipt schemas and protection purposes are unchanged.

## Candidate validation

- 451 selected Linux Core checks PASS, 0 failures/errors/skips, one existing
  deprecation warning. Six new checks cover explicit criteria, non-prefix role
  choices, retained filters/date criteria and provider-ignored role boundaries.
- 121 native .NET query unit tests PASS, 0 failures/skips; build included.
  Eleven new cases cover role continuation, topic switches, malicious/nonliteral
  replies, expiry, outages, cleared results, legacy state and storage bounds.
- 31 runner/release checks and9 transport checks PASS. Old packet assertions and
  resource limits remain unchanged.
- Two initial new fixture cases used a class-only prompt for attendance; their
  setup was corrected to ask for recorded attendance. Their logs remain private.
- Protected SQL and actual4B results are separate and will be appended after
  execution. No pass is inferred from candidate tests.

The D83 model packet has fresh state under standing owner local authorization,
one15minute attempt, the exact D82 cases/order/expectations, unchanged cached
weights/images, context8192, CPU4/GPU0, at most28 completions and the same RAM/
disk/first-failure/cleanup guards. D82 remains6/7PASS,7UNRUN, NOT ACCEPTED.

## Acceptance still open

BUG-AI-0001 and original critical records stay OPEN. Actual model+protected host
outcomes, broad role/record resolution and freeform clarification, all-portal
task/CRUD/compound parity, latency, CI/private-input/physical-device/staging gates
remain. Model-free tests are not90% outcomes or production qualification.
No new downloads of weights, paid compute, main merge or Azure deployment.

## Actual protected host result

Disposable SQL run b396ac013844464493d3187b03535cc0 passes **55 query checks** and
the existing PENTA foundation checks. Twelve added assertions verify the retained
question→literal teacher answer→correct real records, GET-only recovery, denied
actor/tenant/role access, cleared completed/unrelated goals and a revoked actor
unable to resume or mutate pending state. Existing audit rollback, quota, race
and financial snapshot controls remain. Synthetic planner, actual SQL/Identity/
API/domain services; this is distinct from actual model acceptance.

Harness SHA256 f9185fc47ca8ef3be8a1d3149325004db89abe1d2df005f62f3d8b3a527f9a46.
Build0warnings/errors;86application and7Identity migrations, scoped login check,
run-owned database/login/container cleanup pass. Seven existing stopped containers
preserved. Native run started on base3b4599b with candidate files; the saved
source manifest hashes match committed implementation28cef86876bb3e673bc3e37ef0b126244215f46e.
Private source/build/TRX/native records are in .build-check/d83-native and
.build-check/d83-host-tests. No source/expected value changed during that run.

## Actual 4B result

Run2e09f321fa714652843368df0e0ecdd9, Academy28cef86876bb3e673bc3e37ef0b126244215f46e,
Mini fc50fdcef3053ebf74e371e2f3465dff00843fdf: **8/9 PASS, 5 UNRUN, NOT ACCEPTED**.
Query source d1b70c95dcef23d6f2cf01684f6e75c9f633d8f711a5341bf593a46d022f453c;
prompt82b4aad134080112e8478a96790ae00d2dcfdad62d9d6e2d8b95efab66e19b30.
The seventeen actual completions use the unchanged pinned cached4B weights and
images, CPU4/GPU0/context8192 and existing stage budgets.

Former D82 dates-only case passes with list:session:criteria and the exact two
dates. All earlier teacher/subject/domain/current-fees/calendar/batch checks and
the yesterday selector pass. Case9, "Show saved absences for today.", chooses
list:attendance:student_only, although it supplies no student name. The arguments
contain only status=Absent and omit explicit from=Today. Both finish normally;
the missing selected identity predicate is rejected at arguments validation503.
Do not silently drop the identity mask, accept omitted explicit criteria on
refinement, rewrite raw output or change the frozen score. Record type (student
attendance) is still being confused with a particular named-student predicate.

Five UNRUN: class position, unavailable finance, staff clock-in, private contact,
compound write. Previous source passes remain historical, not this source's score.
Owned model/core/probe containers and internal network cleaned, cleanupErrors[],
servicesPreservedtrue, lease released. Source-bound raw replies/metadata and hashed
logs remain private under .build-check/d83-explicit-criteria-regression/
2e09f321fa714652843368df0e0ecdd9. Two RAM admission checks stopped before any
attempt; cleanup released memory without closing documents/meetings. The actual
single-attempt packet was not retried or changed and is now consumed.

## Next continuation

The host's bounded clarification feature is implemented and native-tested. General
role/record resolution and freeform ongoing task dialogue remain. Revisit the
redundant decision about identity roles before values are extracted: represent
each requested identity predicate together with its value/current-source evidence
in one coherent typed decision, preserving required-field/denied-tool checks.
Keep explicit date/status intent, no type-to-name substitution, old context
isolation and the existing task/dialogue/protected adapter foundations. Do not
add an absence-phrase exception, drop mandatory role validation or restart audits.
All release/qualification limits above stay OPEN. Continue Sol High.
