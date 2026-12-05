# D89 required criteria — 5 December 2026

Mini implementation: a77e41b4d20bf67fc35ec484067603e0017d5e3e,
feature branch codex/academy-conversation-core-20261123; published and verified.

The selected session/attendance search now constrains unambiguous explicit dates
in generation. Full closed search/refusal alternatives and bounded fixed tuples
use the actual pinned native subset. Named/quoted dates, role qualifiers, edits,
negation and ambiguity keep the ordinary schema and strict final fidelity checks.
No routing by keyword, post-generation field insertion, clock calculation or
public query.v1 change. Host authorization, money, approval and audit unchanged.

Native source inspection: pinned common/json-schema.cpp prefers items over
prefixItems and oneOf over root properties. Each branch therefore contains the
complete closed shape; fixed tuple lengths 1..6 preserve a required date prefix.
Do not substitute unsupported contains/if or mixed prefixItems/items assumptions.

Validation:
- 521 selected Linux Core checks PASS; separate 21 normative Draft7 schema tests
  PASS using the existing D: test environment. Initial test expectation mismatch
  retained: unavailable tools return unsupported before any provider call, not an
  exception after a call. Corrected test asserts the stronger zero-call behavior.
- 20 runner, 5 isolation, 12 diagnostic transport checks PASS.
- Native run ea5c7b09251b4e6ba705da7faa45a060: 1/1 PASS, exactly one argument
  completion, 21.886 seconds, normal stop. Raw response has from=Yesterday and
  current exact evidence. No missing field was inserted or response rewritten.
  Deliberately fixed legal scope: NOT routing/product/host/SQL qualification.
- Native code identity e76273eea4785773652497bea4125e4c9dee50dec8fee960ba26383774039af4.
- Actual schema hash 18e30acd514c5f5489928ca74ec49f78c5e10f6e5a867d221b84d9e40d80fa1f;
  request hash 65e14a0423aade026e4eba3c6f745545ac5b9347298d5f904a5fea0f40bfdc34.
- Owned resources removed, existing services preserved, cleanup errors zero,
  no downloads, SQL, Azure or paid inference. Raw evidence stays private under
  .build-check/d89-native-required-date/<run>/, including original requests/replies.

D90 subsequently EXECUTED:8/9PASS,5UNRUN, NOT ACCEPTED (Absent omitted).
Run914ee9e8d6674e4a853a09bcf3cb099d; later D91/D92 results in the measured
conversation report. Original acceptance remained: exact D88 fourteen cases/order/expectations,
model/weights/images and resource guards; scope model-selected; fresh single
attempt. No product acceptance claim from the native diagnostic alone.

Exact CI:
- [Academy 212afa3](https://github.com/AcademyDesk/AcademyDesk/actions/runs/47543850389):
  ordinary full verification PASS; paired Core job FAIL at private source access,
  PENTA_SOURCE_READ_TOKEN remains an owner/secure Actions configuration blocker.
- [Mini a77e41b](https://github.com/AcademyDesk/PentaMini/actions/runs/47548336142):
  13 FAIL, 2176 PASS, 1 SKIP, 63 ERROR, 5 subtests PASS. The new 21 checks pass.
  All 76 failed/error summaries are FileNotFoundError for genuine private/original/
  platform inputs. No skipped assertions, fake archives, fabricated hashes/paths
  or private raw-evidence upload. Full-suite status is FAIL, not qualification.

All original critical records and BUG-AI-0001 remain OPEN. Current-model protected
host/Identity/SQL/browser outcomes, broader dialogue and all-role task/compound
parity, latency/capacity, measured eligible 90% outcomes and existing device/
staging/restore/release gates remain. Mini/Plus/Pro unqualified; Ultra deferred.
No main merge, model/default promotion or Azure deployment. Continue Sol High.
