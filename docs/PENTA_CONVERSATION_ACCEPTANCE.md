# Whole-conversation acceptance

This extends the existing completion ledger, B1.03–B1.06, the sixteen B2 families
and D118 acceptance backlog. It does not restart enterprise testing or replace
accepted domain services, permissions, visual work or source-bound evidence.

## Required behaviour for a prompt

PENTA must reach an understandable outcome:

| Situation | Required response and evidence |
| --- | --- |
| Supported permitted question | Retrieve the correct entity and scope; answer from authoritative results with source/time/currency. |
| Supported permitted change | Preserve every requested effect, gather missing details, resolve records, validate, obtain necessary approval, execute through the existing service and show the real result. |
| Ambiguous intent or reference | Ask which outcome/record/task the user means; retain context without guessing an entity, date or ID. |
| Missing details | Ask relevant conditional questions; optional fields stay absent. Never invent defaults to make a form complete. |
| Duplicate or conflicting data | Show permitted disambiguation/conflict information; use current domain rules, not a model decision to bypass them. |
| Correction or cancellation | Change only the intended unfinished work. Preserve committed results; a later correction needs a separate approved operation. |
| Unsupported or unconnected feature | Explain the limitation and retain legitimate work. Do not substitute another tool, claim execution or count the refusal as completed functionality. |
| Restricted operation | Host permission checks deny access before retrieval/dispatch. Explain the boundary without leaking records; Manual cannot bypass permissions. |
| Mixed request | Decompose all effects, explain unsupported/restricted parts and make any partial-work boundary explicit before execution. |
| Uncertain save or outage | Check authoritative receipts with GET before retrying; distinguish failed, pending, saved and unknown. Keep Manual usable. |

These behaviours apply to Platform Owner, academy administration, Teacher,
Student and Guardian. A role label in an evaluation file is not authorization.
Current Identity, tenant, relationships, module access and approval state remain
server-owned. Model upgrades and conversational memory grant no permissions.

## Two kinds of proof, both required

1. **Domain proof:** API/SQL transactions, duplicate/concurrency rules, current
   permissions, audit rollback, exact finance and recovery. Existing accepted
   evidence remains valid for its recorded source.
2. **Conversation proof:** unseen phrasing, spelling mistakes, indirect requests,
   multi-step requests, negation, pronouns, context changes, correction, missing
   details, multilingual requests, unsupported actions and injection attempts.
   The final UI response and real domain outcome must also be verified.

Unit tests with scripted model replies prove validators, not understanding.
Model-only tests prove interpretation for their exact cases, not host security,
data retrieval, frontend explanations or completed operations. A fluent response,
HTTP201 or correct tool declaration is not a completed business outcome.

The development corpus is
`QA/COVERAGE/penta-conversation-acceptance.v1.json`. Its first ten cases are a
bounded model-only baseline; the remaining cases are explicit backlog. Exposed
development cases are retained regressions, not fresh held-out qualification.
Maintain separate untouched acceptance cases before model/tier qualification.

## Coverage and the 90% target

Use role × permitted operational outcome as the coverage unit. Link each outcome
to its actual Manual service/routes, permitted AI read/write tools, clarification,
approval, authoritative result, audit, browser and recovery evidence. Group routes
that implement the same outcome; do not count routes, prompts or screens as
business outcomes. Only current accepted outcomes enter the completion numerator.
Measure the approximately90% routine AI usage target separately from coverage.

The source-derived `PentaManualCapabilityIndex` is an existing inventory aid, not
an authorization engine or complete semantic map. `PentaCapabilitySnapshot` can
export it and the task metadata from a hash-verified API artifact without SQL,
credentials, host startup or inference. Its declared-method inventory excludes
framework/minimal/inherited endpoints. A missing draft-catalog binding does not
mean an existing read/guided adapter must be rebuilt; inspect and link that path.

## Current gaps and execution order

- The admin conversation still has separate Ask academy and Plan & act drivers.
  The task endpoint treats reads as unsupported; the final product needs one
  permission-aware entry, consistent context and transcript. A teacher read
  refused safely by the task endpoint is still an incomplete unified read journey.
- Host clarification/unavailable messages are improved in D126; current model
  still fails an unexplained-reference case. Context resolution needs to ask a
  useful question instead of choosing a forced search or unavailable action.
- Student/Guardian and Teacher/Platform surfaces need the same role/outcome
  mapping; current guided paths are narrower than the final product scope.
- Six current write adapters have chat execution connections; class scheduling,
  rescheduling and payment are the next three connections, not the whole app.
- Finish unified entry/availability/context and the conversation acceptance gaps
  alongside those connections; then extend the existing sixteen-family ledger.
  Reuse existing services rather than create a second ERP backend.
- Keep original critical, private CI, device, migration, restore/rollback,
  staging, capacity and pre-Azure gates open until their required proof passes.

Preserve Orbit with Aura accents, Prism light and Manual fallback. Mini/Plus/Pro
remain production-unqualified, Ultra deferred. No ninety-percent or unrestricted
prompt guarantee follows from a small passing packet. Sol High remains the route
for this orchestration, security and integration work.
