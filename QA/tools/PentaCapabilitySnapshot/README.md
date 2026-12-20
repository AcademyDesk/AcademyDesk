# Model-free capability snapshot

This tool reads static metadata from a hash-verified existing AcademyDesk API
artifact. It never starts the application, resolves a user, calls SQL/Blob/Core,
loads model weights or changes permissions. The output is an inventory aid,
not a runtime capability or authorization response.

Use the already provisioned pinned .NET SDK/cache. The project has no NuGet
package dependencies. For an offline build, pass a NuGet configuration with
empty package sources; do not download tooling to work around a missing cache.

```powershell
dotnet build QA/tools/PentaCapabilitySnapshot/PentaCapabilitySnapshot.csproj `
  --configfile <offline-NuGet.Config> --artifacts-path .build-check/capability

$apiArtifact = '<existing source-bound AcademyDesk.Api.dll>'
$apiSha = (Get-FileHash -Algorithm SHA256 -LiteralPath $apiArtifact).Hash.ToLowerInvariant()
dotnet <built-PentaCapabilitySnapshot.dll> $apiArtifact $apiSha `
  <new-empty-snapshot-directory> <explicit-YYYY-MM-DD>
```

The tool refuses a wrong hash, wrong DLL name, nonempty output directory or
oversized output. Keep generated snapshots in ignored local QA output. The
declared-method index excludes inherited/framework/minimal routes; it is not
the complete endpoint audit. An unbound draft-catalog row can still have an
existing protected read or guided adapter. Inspect that path before rebuilding.

Validate the conversation development corpus without inference:

```powershell
python QA/tools/penta_conversation_breadth.py --check-data QA/COVERAGE/penta-conversation-acceptance.v1.json
python -m unittest discover -s QA/tools -p test_penta_conversation_breadth.py -v
```

`penta-conversation-breadth-local.cjs` is a Desktop-only bounded GPU runner over
the existing cached4B/profile/weights. Its default packet uses ten development
cases; `existing-graph` runs the original three-case model-only graph regression.
It does not verify host permissions, retrieval, final UI text or domain effects.
Keep its artifact/source pins current, create a fresh bounded run record, retain
first failures and the original containers, and never promote a model from this
packet. Do not schedule it in cloud CI or substitute synthetic replies.
