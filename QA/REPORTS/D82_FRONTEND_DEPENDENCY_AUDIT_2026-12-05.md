# Frontend dependency audit remediation — 5 December 2026

Status: isolated install/audit/type generation/typecheck/lint/build PASS.
Source base:058edb9a4b6ada444ebc25c09f39fba838c61bf5 plus the reviewed lockfile.
No page, component, theme, application API or direct dependency changes.

## Trigger and change

Academy CI [47494648539](https://github.com/AcademyDesk/AcademyDesk/actions/runs/47494648539)
passed all 2,804 API tests, then failed its dependency audit with one critical
and one low vulnerability. Later frontend/SQL/container stages were skipped.

Two transitive lock entries change, retaining registry URLs and SHA512 integrity
values returned by npm's resolver:

| Package/path | Before | After |
| --- | --- | --- |
| cross-spawn | 7.0.6 | 7.1.2 |
| @typescript-eslint/typescript-estree/node_modules/minimatch | 11.0.9 | 11.0.10 |

The cross-spawn update covers the Windows command/argument injection advisories:
[GHSA-ghv9-86vm-4v8m](https://github.com/advisories/GHSA-ghv9-86vm-4v8m),
[GHSA-m6qr-m48x-3xhh](https://github.com/advisories/GHSA-m6qr-m48x-3xhh),
[GHSA-w3gc-668g-rf8f](https://github.com/advisories/GHSA-w3gc-668g-rf8f).
The minimatch patch addresses
[GHSA-3924-r96c-gp9w](https://github.com/advisories/GHSA-3924-r96c-gp9w).
Root minimatch remains 3.1.5. No manifest/range override, forced audit upgrade,
unrelated bundled-lock metadata, npm upgrade or assertion change is included.

## Actual local validation

Tracked web files were copied to a fresh private D: candidate, excluding local
environment files. All npm cache/download/install/build output stays on D:.
Lock SHA256:3fc73b5f62848ee73e66fceb2417f691b3485e81cb905eb374f04bc01b8b8966.
The candidate and intended repository lock hashes match and remain unchanged.

- npm ci --ignore-scripts: PASS, 359 packages installed, 19 seconds.
- npm audit --json: PASS, zero info/low/moderate/high/critical vulnerabilities.
- next typegen: PASS.
- tsc --noEmit: PASS.
- ESLint: PASS, 0 errors and 60 warnings. These warnings remain visible and are
  not suppressed. Install also reports ESLint 9 deprecation; no major upgrade is
  folded into this targeted remediation.
- Production build and project postbuild: PASS, 90 static segments, 89 aliases
  created and one unchanged. This is build evidence, not portal visual acceptance.
- Git diff checks: PASS; lock diff is six lines replaced, only two package entries.

Initial standalone typecheck lacked Next-generated LayoutProps. That failure is
retained in before-typegen-result.json/typecheck.log. Running the existing CI
sequence (next typegen before tsc) resolves it; no type declaration, application
source, compiler assertion or CI requirement was weakened.

Private logs, manifests, original resolver output and failed preparation evidence
are under .build-check/d82-web-security and .build-check/d82-native. Validation
uses the existing exclusive lease and unchanged 3 GiB RAM guard. Docker returns
to its initial stopped state after owned tests; seven existing stopped containers
and all images/volumes remain intact. No paid resources or Azure use.

## Limits and next checks

The new lock needs exact published-SHA CI. The paired Core job still requires
secure read-only PENTA_SOURCE_READ_TOKEN configuration. Mini full-suite original
input/platform failures, the actual 4B semantic scope failure and all existing
enterprise/device/staging/release requirements stay open. Full frontend tests
requiring current source-bound finance/private-media SQL/browser evidence are
not claimed by this isolated type/lint/build result. Continue their existing CI
and native program. This dependency patch does not qualify AI or production.
