# Invoice reference collision repair — 5 December 2026

Shared issuance code had899possible suffixes per timestamp. A new1,000-invoice
same-clock test on unmodified source fails deterministically: expected1,000
distinct references, actual600. Logs/TRX are retained privately. The test also
requires the existing40-character bound and exact persisted amount/currency/
reference readback.

New invoice references use the persisted invoice identifier, matching the
existing payout-reference approach. Distinct saved identifiers produce distinct
references, independent of request timing. The36-character reference fits the
current schema. Manual and protected PENTA issuance reuse this same service.
Existing records are not rewritten; no migration, ledger calculation, currency,
approval or tax-policy change is made. Statutory numbering/compliance acceptance
is not claimed by a technical-reference fix.

The combined source passes all **2,816 API tests**,0failed/0skipped, including the
new same-clock regression and all121query tests. Private evidence is under
.build-check/d83-invoice-reference. The exact baseline failure remains retained.
Native SQL reconciliation and normal/adjusted races will be recorded separately;
their original runner and assertions remain unchanged.

Hosted Academy3b4599b run47496195992 passed its dependency audit/type/lint/build
preparation, then failed AdjustmentRace invoice creation with HTTP500. The masked
server exception is insufficient to prove that failure's precise cause. The
reference-collision defect is independently proven. Do not fabricate a matching
SQL exception or label the entire hosted run passed after this local repair.

[Issue](../ISSUES/BUG-DATA-INVOICE-REFERENCE-001.md). Main, Azure and production
databases remain untouched. Original financial critical records stay OPEN.

## Current native results

Source4e79912586bbc3a0e53d691158e852f6509f326b, rebuilt harness SHA256
ef91944a072ef279352020a789e7acbe7a4074ad4295e7d615ee59f7ba9b3c99:

- Reconciliation PASS: original invoice1000/reconciled600/balance400, rejected
  excess500 with unchanged SQL, plus exact settlement, voided exclusion, consumer
  document/dashboard/reminder and one-cent/no-change cases.
- CollectionRace **5/5 PASS**: each pair exactly201/400, existing rejection
  message verified, collected1000, two payment rows, no429.
- AdjustmentRace **5/5 PASS**: each pair exactly201/400, rejection verified,
  collected800 after approved200 reduction, two rows, no429.

Run IDs and owned resources are recorded in the private module logs. Every run
applies86application/7Identity migrations and removes its database/login/container.
Seven pre-existing stopped containers are preserved; no new container remains.
The unchanged3GiB guard paused before the second module; the passed first module
was retained and not repeated. The remaining two resumed only after memory
reclamation, matching the same source and harness hash. No assertion, runner,
request pacing or financial rule was weakened. Logs/TRX/manifests remain private.

These are current native passes, not full finance/browser/device/hosted release
closure. BUG-DATA-0001/0002 and the reference issue remain OPEN for their existing
remaining gates. No production data or Azure action occurred.
