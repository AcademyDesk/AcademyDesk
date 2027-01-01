# D133B — frontend dependency audit repair — 1 January 2027

The React lifecycle repair is published as70283c45299fd32611247889fff8ec1440c0bc10.
[Exact run53092006918](https://github.com/AcademyDesk/AcademyDesk/actions/runs/53092006918)
passed3036 API tests, then failed the frontend dependency audit with2 moderate and
1 high finding. TypeScript/lint and downstream ordinary checks were SKIPPED.
The paired Core job separately failed its private-source credential prerequisite.
Neither job is a successful release gate.

## Narrow correction

The isolated npm resolution/installation updates only development dependencies:
js-yaml4.3.2→4.3.3, @isaacs/nonrecursive-glob-match1.1.0→1.1.15,
the TypeScript-ESLint nested minimatch11.0.10→11.0.33 and its brace-expansion
5.0.13→5.1.6. npm also records six already-bundled optional WASI metadata entries
under the unchanged Tailwind package. All10 changed lock entries are dev-only.
Direct package declarations, Next16.4.5, React19.2.8, runtime versions, source,
policy and audit severity threshold are unchanged. No force/major audit fix,
script approval, global package install or audit exception was used.

Relevant upstream advisories: [js-yaml](https://github.com/advisories/GHSA-2xrw-5p2q-h55j),
[DFA cache](https://github.com/advisories/GHSA-69rp-mmxg-f33g),
[minimatch merge](https://github.com/advisories/GHSA-p9q2-3w37-w9wr),
[options cache](https://github.com/advisories/GHSA-49wm-jrhm-7jr8),
[inherited options](https://github.com/advisories/GHSA-2mvf-44v5-7m6v),
[row expansion](https://github.com/advisories/GHSA-x3pc-7mcg-p4r2).

## Current local evidence

- Isolated D:-only npm ci with lifecycle scripts disabled:359 packages installed,
 360 audited, zero known vulnerabilities. Existing environments remain intact.
- Full frontend lint192files:0errors,60existing warnings, no rules disabled.
- Actual isolated Next export, static-segment preparation and generated TypeScript:
 PASS, current web sources unchanged through validation.
- Private proof: .build-check/d133b-dependency-review.json,
 d133b-install.log, d133b-eslint-summary.json, d133b-web-result.json.
- Prior D133A141client and actual4B17browser+9native/18completion checks are retained
 at their original source/export; they were not rerun or relabelled as this lockfile.
 No conversational UI/runtime logic or model/Core code changed in this repair.

Recheck hosted CI against this repair's exact published SHA. The private Core
PENTA_SOURCE_READ_TOKEN blocker and original Mini archive/Windows requirements
remain. Source-only backend Teacher-read work is a separate checkpoint; this
commit does not claim it is connected to conversation. No main/Azure/paid compute,
external inference, model download/training/activation or production changes.
Mini/Plus/Pro remain unqualified, Ultra deferred;90% outcomes unmeasured.
