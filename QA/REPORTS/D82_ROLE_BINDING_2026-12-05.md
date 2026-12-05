# D82 role-bound query integration — 5 December 2026

Status: implementation/model-free validation complete; actual model acceptance
pending. Route Sol High. Continues the current enterprise/task program.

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
