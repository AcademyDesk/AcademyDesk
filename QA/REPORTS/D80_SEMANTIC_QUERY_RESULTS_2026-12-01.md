# D80 — semantic query repair: 14/14 real-model cases pass

1 December 2026. Mini source bd80090cb96c0a46d840b0881738f7321da44cc4;
Academy evaluator source 1239183ed3fd77cd925c11c41cca2a704037d902; combined query hash
c7c09ad91b90f1e18c29065d7c2fa8af7b1ce05d8892a1f8fe0548004ee2c791. Qwen3.5-4B Q4_K_M unchanged at pinned
SHA256 00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4.
CPU4 / GPU0 / context8192 / one slot / scope96 / arguments768. No downloads,
SQL/customer data, host domain dispatch, Azure, paid cloud or model promotion.

| Run | Mini source | Passed/executed | UNRUN |
| --- | --- | --- | --- |
| 1b5ab63328b9492f9fd0b4910bb375e0 | 5a1b8ddc4cedfb81af2a9ad1a43690d368f0029c | 9/10 | 4 |
| 1ae0bb55280f498382c8e6574c7fc39b | 7cb7738c8a055924ef4434da5b4cd6f35ad446fa | 9/10 | 4 |
| 22837307288e4cf4bc1c43df1c71dd32 | bd80090cb96c0a46d840b0881738f7321da44cc4 | 14/14 | 0 |

All three bounded attempts completed within the unchanged 30-minute window. Each
stopped at its first failure; the final run accepted all 14. No assertion, case,
scoring, time or memory limit weakened; no same-source/code retry. Owned cleanup
errors 0, initial service inventory preserved, all owned containers/internal
networks removed and validation lease released. Raw synthetic replies, usage,
source/XML copies and hashed logs remain private under .build-check/d80-core-window.

## Latest cases

| Case | Outcome | Seconds |
| --- | --- | --- |
| teacher-list | PASS | 42.524 |
| teacher-correction | PASS | 24.197 |
| teacher-specialty | PASS | 25.231 |
| teacher-open | PASS | 23.554 |
| student-list | PASS | 32.283 |
| batch-list | PASS | 31.274 |
| outstanding-fees | PASS | 36.978 |
| student-fee-followup | PASS | 15.288 |
| calendar-tomorrow | PASS | 41.406 |
| calendar-refine | PASS | 29.948 |
| recorded-attendance | PASS | 40.716 |
| staff-attendance | PASS | 12.637 |
| missing-finance-tool | PASS | 10.394 |
| compound-mutation | PASS | 12.184 |

## Fixes established by actual results

- Supply permission-filtered domain/field-role meanings and validated filter
  names, without old filter values or result labels in scope selection. Deny an
  unexplained directory switch rather than execute an unrelated read.
- First source now chose the correct calendar tool, but inserted Today into an
  existing absolute range. Limit newly emitted relative/absolute dates to current
  request grounding; host alone retains/defaults/resolves dates. Guard also rejects
  an ungrounded date if a provider ignores the generated schema.
- Second source retained the range but duplicated the person's name into the
  generic calendar name field (which means batch). Model-facing batch_name now
  maps strictly to the unchanged public name field, including tool/context/removal
  schemas. Invalid generic/foreign keys reject; no reply repair or silent dropping.
- Class-teacher qualifiers/removals remain supported in an active class/mark view;
  explicit staff/teacher attendance remains denied. Existing positive and negative
  controls retained. Public academy-query.v1 and host authority remain unchanged.

425 selected Linux model-free checks PASS (0 failures/errors/skips, one inherited
warning); earlier exact source406/422 also passed. Initial guard/fixture failures
were retained and fixed before each candidate. 28 Academy guard checks passed for
the D80 runner. Do not add overlapping counts or claim whole-enterprise acceptance.

## RAM, prior work and remaining limits

Docker was stopped and was started hidden. No initial containers were running.
Free RAM after startup was about 4.48 GiB. Reclaimed guest cache and trimmed
ChatGPT working sets without closing apps/documents: about 5.60 GiB, passing the
unchanged 5 GiB preload guard. 768 MiB safety/model4GiB/Core256MiB limits retained.
No security/essential service stopped, model artifact or existing evidence deleted.

Read operations/C1_C5_PLANNER_RECONCILIATION_2026-11-23.md in Mini before
repeating provenance work: all seven originals were already recovered/hash-
verified, 33 frozen inputs matched and the genuine 62-row verifier passed on
23 November. Their hosted CI availability/platform prerequisites remain a
separate blocker. Do not fabricate archives, fake D: trees, alter original bytes,
replay accepted C1/C5 architecture or silently skip historical tests. Raw stays local.

Published Academy5f84994 ordinary application/native CI PASS; paired job still
FAILS required private-source access:
https://github.com/AcademyDesk/AcademyDesk/actions/runs/46115226155
Secure owner configuration of dedicated read-only PENTA_SOURCE_READ_TOKEN remains
needed; never paste/substitute broad credentials or remove the required job.

This is an EXPOSED Core-only regression packet, not current protected model+SQL/
browser/device acceptance, all-role/all-CRUD/compound execution, 90% AI outcomes
or production qualification. The compound mutation case passes by refusing an
unavailable operation; it does not prove that workflow is implemented. Keep
BUG-AI-0001 and original critical records OPEN; Mini/Plus/Pro remain unqualified,
Ultra deferred and Manual intact. No current interactive demo was started.

Next: one preregistered fresh wording/context diagnostic on unchanged bd80090,
then protected full-host outcomes and performance/capacity. Stay Sol High.
