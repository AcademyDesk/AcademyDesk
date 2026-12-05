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
