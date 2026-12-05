# D82 role-bound query integration — 5 December 2026

Status: implementation/model-free validation complete; actual model acceptance
NOT ACCEPTED (6/7PASS,7UNRUN). Native43query checks PASS separately.
Route Sol High. Continues the current enterprise/task program.

## Source and behavior

Academy baseline53f3fe03112b383f1a0225e5138665c745327b42, Mini baseline42d26ae5
and implementation7c31b348bb4ba87bcd92ce856468a818180007a9, published on its
existing feature branch. Main is untouched. Existing unrelated untracked work
and local evidence remain. Frozen legacy Mini paths and model weights unchanged.

The scope step now selects domain/mode AND requested identity roles through one
closed categorical action. For classes, batch and teacher are distinct. For
recorded attendance, student/batch/teacher are distinct. The argument schema and
independent compiler reject off-role additions/removals and missing selected
roles instead of ignoring fields or returning a broader list. Explicit combined
roles, including equal labels, are supported. Same-task context/date retention
remains; role filters need not be regenerated. Only compatible current reference
families appear as position/current actions. No third inference stage.

Host PentaQueryIntentGuard independently denies a name newly assigned to multiple
roles without explicit role intent. It does not infer IDs, silently drop fields,
grant permissions or perform lookups. Explicit equal-label roles and existing
unchanged filters pass. Current actor/tenant/tool/audit/domain rules stay intact.
Public academy-query.v1 fields/receipts are unchanged. UI/Manual behavior and
ledger calculations are unchanged.

## Verification

- 445 selected Linux Core tests PASS,0 failures/errors/skips, one existing
  Starlette deprecation warning.425 previous assertions retained plus20 new role
  checks; fixture adapters emit the new internal action IDs.
- 110 native .NET query tests PASS,0 failures/skips; API/test build included.
- 30 Node runner/release/security checks PASS,0 failures/skips.
- 9 diagnostic transport checks PASS, including actual unchanged byte forwarding
  of reviewed role actions and rejection of arbitrary role targets.
- Git diff checks PASS. Private logs/XML/TRX retained under .build-check. The
  first iteration's no-reference behavior failure was fixed in source; three
  new fixture setup failures were fixed without weakening expectations.

Real-model packet D82_ROLE_BOUND_4B_REGRESSION_2026-12-05.json replays every D81
case, expected value and order unchanged, with the same model/resource limits,
one15minute attempt and at most28 completions. Fresh state/authorization binding
under standing owner permission. No automatic retry, repairs or source/expectation
edits during the attempt. Raw replies and first-failure/UNRUN records stay private.
Results will be appended only after actual execution. The private host pin stays
bd80090 pending measured compatibility; this candidate is not automatically live.

## Still open

Historical D80 exposed14/14 and D81 fresh4/5+9UNRUN remain distinct. Masks cannot
prove the scope role itself is always correct. Authorized name/role resolution
and retained unresolved goal/name clarification remain D82 follow-on work.
Protected current-model API/SQL/receipt recovery and browser/device outcomes,
all-portal conversational CRUD/compound parity, latency, genuine hosted CI input/
private-source gates and existing release acceptance remain. No90% outcome or
production/default/tier qualification. BUG-AI-0001 and original critical records
stay OPEN. No Azure/paid compute/main merge or production data changes.

## Actual D82 model replay

Run2e04d0b983cf4abdb285cb45de320b64, Academy32d7dcc48b373548c24e4b3fc49133bb2770ce89,
Mini7c31b348bb4ba87bcd92ce856468a818180007a9. Query source hash
d98bd627c95685b3b4cf3cef3f5742e9bdb39f9ce6f5920adc070e44bd9e71aa;
prompt hash30a1be3f115fa74c97ff81e05200b79962140ef51cc74b181b310fd2e633ea36.
Cached pinned Qwen3.5-4B Q4_K_M, CPU4/GPU0/context8192,13 actual completions.

6/7PASS,7UNRUN, NOT ACCEPTED. Former D81 person qualifier now uses teacher only
and retains exact dates; batch-only qualifier passes too. Dates-only request
"Find classes from 5 December 2026 through 8 December 2026." chooses
list:session:batch_teacher at scope. Arguments correctly contain only the two
dates; no teacher or batch names. Both completions finish normally, no truncation.
The required-role check rejects the contradiction with503. The observed remaining
defect is scope-role over-selection, not date parsing, an outage or weight size.
Do not bypass the check, silently drop requested roles, rewrite replies, alter
expected values or retry the consumed packet. Improve semantic role grounding
and clarification with generic tests before a fresh bounded source test.

Seven UNRUN: yesterday, recorded absences, class position, unavailable finance,
staff clock-in, private contact and compound write. Original D81 history remains.
All raw replies, metadata, XML and execution records stay private under
.build-check/d82-role-bound-regression/2e04d0b983cf4abdb285cb45de320b64.
Model/core/probe logs preserved with hashes; cleanup errors[],servicesPreservedtrue,
owned network/containers removed, lease released. No current frontend/default pin
promotion from this partial Core result.

## Protected native acceptance

Academy058edb9a4b6ada444ebc25c09f39fba838c61bf5, SQL run
e60b9e4f588840a7bbc7d36755e38c2f:43query SQL/Identity/API checks PASS, plus the
existing foundation/dispatched-outcome/quota/approval/5-of-5 conversation race
checks. Build0warnings/errors; harness SHA256
9b4190a232e31c5d706b31c56d598490412ba6572dd9098fc0bfba2500a2ae14.
86application and7Identity migrations apply to run-owned databases. Scope runtime
login verified, run-owned database/login/container removed, seven existing stopped
containers preserved, no new containers left. Synthetic planner, actual typed
domain/financial reads; not combined real-model host acceptance.

Four new assertions verify malformed duplicate-role denial without records,
GET-only recovery without inference, explicitly requested equal-label roles and
unchanged domain/financial snapshot. Old scripted class/attendance plans had
unrequested batch/student filters: those fixtures now emit only the original
request's teacher predicate. Existing result/date/tenant assertions are retained;
the formerly malformed shape is an explicit negative test.

First native invocation was blocked before SQL by Windows PowerShell execution
policy; that log/result is retained. Second invocation used a process-only
ExecutionPolicy flag to run the authorized repository script, with no persistent
machine/user policy change. Native receipt/audit fault traces are expected negative
tests; final exit0 and43query checks PASS. Private build/native logs and result in
.build-check/d82-native. No source/SQL assertion was weakened.

## Exact-source CI

- Academy32d7dcc: [run47494648539](https://github.com/AcademyDesk/AcademyDesk/actions/runs/47494648539).
  All2804API tests pass. Ordinary job then fails npm audit: one critical and one
  low dependency issue; frontend/SQL/container stages after it are SKIPPED.
  Paired Core job fails missing PENTA_SOURCE_READ_TOKEN before checkout. It still
  needs secure read-only Contents access to AcademyDesk/PentaMini; no credential
  is printed/reused, no required job removed.
- Mini7c31b348: [run47494535506](https://github.com/AcademyDesk/PentaMini/actions/runs/47494535506).
  13failed,2079passed,1skipped,63errors,5passedsubtests,2warnings. All76 failure/error
  summary rows are FileNotFoundError for genuine original private/Windows inputs.
  This is not a green full suite. Accepted original recovery is not redone; no
  manufactured paths/hashes, archive publication, test removal or score changes.

Dependency remediation is a separately validated lock-only change: isolated
install, zero-vulnerability audit, type generation/typecheck/lint/build PASS.
See D82_FRONTEND_DEPENDENCY_AUDIT_2026-12-05.md. Above runs remain historical
exact-source results even after later publication.
