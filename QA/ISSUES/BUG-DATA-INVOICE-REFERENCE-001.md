# BUG-DATA-INVOICE-REFERENCE-001 — Burst invoice issuance can collide on references

| Field | Value |
| --- | --- |
| Status | OPEN — bounded repair and validation in progress |
| Priority | P1 |
| Confirmation | Deterministic same-timestamp issuance test |
| Scope | Shared Manual/PENTA InvoiceIssuance.Create |
| Baseline | 28cef86876bb3e673bc3e37ef0b126244215f46e |
| Production data | Not accessed or changed |

The existing generator uses an epoch-second prefix plus Random.Shared.Next(100,
999), giving899suffixes for one timestamp. A test issuing1,000 invoices at a
fixed timestamp produces only600distinct references and fails before saving.
The SQL schema uniquely indexes (AcademyId,InvoiceNumber). Distinct valid requests
can therefore fail on the generated document reference.

Separately, hosted run47496195992 stops during AdjustmentRace invoice preparation
with HTTP500 instead of201. Its underlying server exception is not exposed in
the available log, so this is not attributed conclusively to that generator.
The independent reference-collision defect is proven by the new baseline test.

Repair: new references derive from the invoice's own persisted identifier,
following the existing payout-reference pattern. The36-character value fits the
existing40-character column. Existing invoice references are retained. No new
sequence/migration, amount, currency, status, approval, permission or tax-rule
change is included; no statutory numbering/compliance acceptance is claimed.

Acceptance requires the new burst/readback regression, combined API checks,
unchanged real SQL reconciliation and both collection-race modules, exact-SHA CI
and existing finance/browser/release review. Keep this record OPEN until those
required final verifications are accepted. Do not slow requests or weaken races
to conceal collisions. Private evidence: .build-check/d83-invoice-reference.

Current bounded verification:2,816/2,816API tests PASS; new same-clock test now
passes exact readback. Reconciliation and normal/adjusted collection races PASS,
both5/5 with201/400, two rows, expected totals1000/800 and no429. Source4e799125.
Existing financial records, assertions and issue closure requirements are retained.
