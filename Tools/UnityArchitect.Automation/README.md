# Unity Architect Automation

This bridge asks the Unity Editor already owning the project to import current
filesystem changes, report compiler diagnostics, and run focused Edit Mode
tests without Unity MCP or visible UI control.

The Editor must be open. The Editor runs one request at a time; a second client
waits in line (`queue/` tickets, first come first served) instead of failing.
`--queue-timeout` bounds the wait (default 600 s) and `--no-queue` restores the
immediate `busy` answer. Every result is accepted only when its token and
canonical source hash match the request.

## Who uses an asset: `find_references.py`

```sh
python -B Tools/UnityArchitect.Automation/find_references.py --path Assets/Game/Shell/Persistent/Prefabs/Rewards/RewardFlyIcon.prefab --also ../level-base
```

It reads the GUID from the `.meta` of each `--path` (an asset, a prefab or a script) and lists, per project, every
prefab, scene, asset and other Unity file under `Assets` and `ProjectSettings` whose text holds that GUID, as
`file:line`. A path without a `.meta` is listed under `noMeta`. `--also` adds a template or a game; files it shares
with this repository (the same path, such as a copied Shell) are left out. Unity files saved in binary mode and
references made through a string (an Addressables address, a `Resources.Load` path) are not found: search those by
hand.

## Which tests to run: `find_tests.py`

```sh
python -B Tools/UnityArchitect.Automation/find_tests.py --since HEAD --also ../level-base --also ../food-sort
python -B Tools/UnityArchitect.Automation/find_tests.py --path Assets/Game/Shell/Persistent/Runtime/Rewards/Wallet.cs
```

It reads the changed C# files (`--path`, or `--since <ref>` for the git diff plus untracked files), takes the types
they declare at namespace level, and lists, per project, the test fixtures that name a changed type (`direct`), that
name a type of a file using it (`user`), or that changed themselves (`changed`), with each fixture's assembly. Pass
the assemblies as `--assembly` and the fixtures as `--test-name` to `unity_slots.py` or `unity_automation.py`.

`--also` adds a template or a game that uses this code; files it shares with this repository (the same path, such
as a copied Shell) are left out, so only its own code counts. It matches names as words in the text, so it can list
a fixture more than needed, never one that names a changed type. It does not trace prefabs, scenes or assets (they
are listed under `notTraced`) or code that reaches the type through reflection or a string: add those tests by hand.

## Which runner to use

| Need | Use |
| --- | --- |
| Quick check while you work in the open Editor | `unity_automation.py` (shared Editor, queued) |
| Agent sessions or long runs that must not wait for each other | `unity_slots.py` (own slot per session) |
| Play Mode | The open Editor's Test Runner |

## Parallel sessions: `unity_slots.py`

Unity locks a project folder to one process, so sessions cannot test in parallel inside one project. A slot is a
separate project folder with its own `Library` (copied from the main project once) whose `Assets`, `Packages`,
`ProjectSettings` and the local package folders the manifest names (`file:../X`) are junctions to the session's git
worktree. Each run starts batch-mode Unity in the slot, so a broken compile in one session never stops another.

```powershell
python Tools/UnityArchitect.Automation/unity_slots.py test --session shop-fix `
  --assembly UnityArchitect.Affected.Tests --test-name Namespace.FixtureTests
python Tools/UnityArchitect.Automation/unity_slots.py list
python Tools/UnityArchitect.Automation/unity_slots.py release --session shop-fix --remove-worktree
```

- The session's code lives in `<repo>-sessions/<session>` (created from `HEAD` when missing; pass `--worktree` for
  another folder, also the main project). Edit and test there; uncommitted changes are tested as they are.
- A session keeps its slot, so later runs only recompile what it changed. Up to `--max-slots` (3) slots; when all
  run, a session waits in line (`--queue-timeout`, 1800 s) and then takes the least recently used free slot.
- Slots live in `~/.unityarchitect-slots/<project>`, not `%LOCALAPPDATA%` (Microsoft Store Python redirects writes
  there). Results and logs are in its `results/`. Set `UNITY_EXE` when the Editor is not under Unity Hub.
- Exit codes: 0 passed, 1 failed or rejected, 2 input or environment error, 3 still queued.
- Batch mode writes Editor-generated changes (`.meta`, provider settings) into the session worktree like the Editor
  does; leave them out of commits.

Measured on game-architecture (Library 3 GB, one fixture): a new slot copies Library in about 30 s and its first run
takes about 4 minutes (full compile at a new path); a rerun with unchanged code takes about 60 s; switching a slot to
different code takes 100-140 s. Two sessions ran side by side in the same time as one.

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
