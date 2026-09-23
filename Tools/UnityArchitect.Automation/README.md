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

The default `unity-test-runner` backend retains Unity's complete Edit Mode
lifecycle. When a verified fixture group uses only plain NUnit contracts, an
explicit backend can bypass Unity Test Runner package-wide prebuild hooks:

```powershell
python Tools/UnityArchitect.Automation/unity_automation.py test `
  --runner nunit-contract `
  --path Assets/UnityArchitect/Path/ChangedFile.cs `
  --assembly UnityArchitect.Affected.Tests `
  --test-name Namespace.ExactFixtureTests
```

`nunit-contract` is fail-closed and never an automatic fallback. It requires
one or more exact fixture names and exactly one declaration directly on each
fixture (not inherited, assembly-wide, or method-only):

```csharp
[Property("UnityArchitect.NUnitContract", "ContextFree")]
public sealed class ExampleContractTests
{
    // Reviewed tests, setup, teardown and called code do not require
    // Unity SynchronizationContext, PlayerLoop or Test Runner lifecycle.
}
```

This is a reviewed compatibility promise, not automatic call-graph analysis.
Do not bulk-annotate fixtures merely because they use `[Test]` or return `Task`.
Unknown compatibility uses `unity-test-runner`; existing unannotated fixtures
remain runnable there. A declaration cannot override the existing exclusions.
The direct backend rejects wildcards, Unity test attributes,
Unity test lifecycle interfaces, coroutine tests, missing assemblies, partial
or zero discovery, skipped or inconclusive tests, stale source, timeout, and
missing NUnit XML. Use the default backend for `[UnityTest]`, Play Mode,
`IEnumerator`, `UnitySetUp`/`UnityTearDown`, prebuild/post-build setup, and any
other Unity Test Runner extension.

The direct backend executes selected NUnit work on Unity's main thread and
temporarily detaches the synchronization context so pending `Task`
continuations cannot deadlock the Editor. It also rejects apartment,
parallelizable, and dedicated-thread semantics. A test may use Unity objects
only in its synchronous main-thread portions; Unity object access after an
asynchronously incomplete await requires the default Unity Test Runner path.
Code using context-dependent Task-to-UniTask conversion also requires that
path, even when its test method has only `[Test]`. A backend rejection is not
a product assertion failure and must not trigger changes to runtime threading.

Before Test Runner execution, the Editor waits until compilation is complete
and both Unity artifact versions remain unchanged for the bounded asset
database quiet period. A compilation or domain reload returns the request to
that same gate. Existing request-bound paths under `Assets` and embedded
package content are explicitly queued with `ForceUpdate`; `.meta` files and
root package configuration are handled by the following project refresh rather
than passed to `ImportAsset`. The active request state is persisted before any
Asset Database call. Import, compilation, and domain reload then proceed under
Unity's normal asynchronous lifecycle instead of forcing a reload from inside
the bridge update callback. The artifact-version quiet gate still prevents
Test Runner from starting while Asset Import Workers publish source artifacts.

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
