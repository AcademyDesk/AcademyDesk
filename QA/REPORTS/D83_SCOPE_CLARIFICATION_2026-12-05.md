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
