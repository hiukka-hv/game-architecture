# Unity Architect Automation

This bridge asks the Unity Editor already owning the project to import current
filesystem changes, report compiler diagnostics, and run focused Edit Mode
tests without Unity MCP or visible UI control.

The Editor must be open. Only one request may be pending or active at a time.
Every result is accepted only when its token and canonical source hash match the
request.

## Compile

```powershell
python Tools/UnityArchitect.Automation/unity_automation.py compile `
  --path Assets/UnityArchitect/Path/ChangedFile.cs `
  --assembly UnityArchitect.Affected.Assembly
```

## Focused Edit Mode tests

```powershell
python Tools/UnityArchitect.Automation/unity_automation.py test `
  --path Assets/UnityArchitect/Path/ChangedFile.cs `
  --path Assets/UnityArchitect/Path/ChangedTests.cs `
  --assembly UnityArchitect.Affected.Tests
```

Repeat `--path`, `--assembly`, or `--test-name` as needed. A test request
always imports and verifies source before Test Runner execution. Compiler
errors, stale source, missing assemblies, zero discovered tests, failed tests,
and timeout fail closed.

Before Test Runner execution, the Editor waits until compilation is complete
and both Unity artifact versions remain unchanged for the bounded asset
database quiet period. A compilation or domain reload returns the request to
that same gate. Existing request-bound paths under `Assets` and embedded
package content are explicitly imported with `ForceUpdate` and
`ForceSynchronousImport`; `.meta` files and root package configuration are not
passed to `ImportAsset`. This prevents package prebuild hooks from entering
synchronous Package Manager work while Asset Import Workers still publish
source artifacts.

The client prints a compact terminal summary by default. It preserves the
freshness identity, compiler and test counts, requested-assembly verification,
failures, and NUnit XML path without repeating the complete Unity assembly
catalog. Add `--full-result` only when the raw result is needed for diagnosis.

Batch all approved filesystem changes and deterministic local checks before
one bridge invocation. Pass every changed source path and required assembly in
that request instead of refreshing or running global validation after each
file.

Transient request, active-state, JSON result, and NUnit XML files live under
`Library/UnityArchitect/Automation` and are not package or source artifacts.

This first version intentionally supports Edit Mode only. Play Mode, device,
visual, performance, and concurrent manual Test Runner validation remain
separate evidence boundaries.
