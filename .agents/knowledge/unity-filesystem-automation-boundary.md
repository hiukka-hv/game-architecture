# Unity Filesystem Automation Boundary

## Problem and context

Unity MCP added substantial latency to repeated source import, compiler, and
focused test checks. Static compilation alone could not prove that the Unity
Editor owning the project had imported current source, while old Test Runner
results could appear valid without a freshness identity.

The project now provides a non-UI filesystem bridge in
`Assets/UnityArchitect/Foundation/Platforms/Unity/Automation` and a client at
`Tools/UnityArchitect.Automation/unity_automation.py`. The bridge complements
rather than replaces live scene, Console, Play Mode, device, visual, and
performance evidence.

## Invariants

- Codex remains the logic, scope, permission, and result owner.
- The Editor must be open and idle enough to process the request.
- Only one request may be pending or active at a time.
- A terminal result is current only when schema, operation, token, and canonical
  source hash match the request.
- Source paths remain project-relative, cannot escape the project, and cannot
  identify generated roots such as `Library`, `Temp`, or `Logs`.
- Compiler errors, missing requested assemblies, zero discovered tests, failed
  or inconclusive tests, stale source, invalid protocol, and timeout fail
  closed.
- Expected automation failures are written to the terminal JSON result and use
  normal informational logging; they do not add a redundant Console warning.
  Corrupt bridge state and compiler failures remain genuine error surfaces.
- Request, active state, and result writes are atomic. Transient state belongs
  under `Library/UnityArchitect/Automation`, never package or source content.
- Request-bound Unity asset paths are explicitly imported with both
  `ForceUpdate` and `ForceSynchronousImport` before the bridge observes the
  quiet period. A source compilation alone is insufficient freshness evidence
  because a `MonoScript` artifact can still be queued on an Asset Import Worker.
- The initial protocol supports focused Edit Mode tests only and must not run
  concurrently with a manual Test Runner session.

## Reusable procedure

1. Finish the complete approved filesystem batch before requesting Unity
   evidence. Use one bridge request for the batch rather than refreshing or
   running global validation after each file.
2. Run deterministic source, Python, authoring, and temporary compiler checks
   first so obvious failures do not enter the Editor.
3. Invoke the client with every changed source path that binds the evidence and
   every required assembly:

   ```powershell
   python Tools/UnityArchitect.Automation/unity_automation.py test `
     --path Assets/UnityArchitect/Path/ChangedFile.cs `
     --path Assets/UnityArchitect/Path/ChangedTests.cs `
     --assembly UnityArchitect.Affected.Tests
   ```

4. Accept only a terminal JSON result with matching schema, operation, token,
   and source hash. Require compiler error count zero, every requested assembly
   in discovery, and a nonzero test count. Use the compact result for the
   normal gate and request `--full-result` only when diagnosis requires the
   complete assembly catalog or raw evidence.
5. Preserve the NUnit XML path when full per-test evidence is useful. For an
   Edit Mode test that enters Play Mode, record the XML timestamp before the
   request. If domain reload prevents a terminal bridge callback, accept only a
   newly written XML result containing the exact requested test name, expected
   test count, and passing result. Report this as composite runtime evidence,
   never as a successful bridge terminal result.
6. For architecture changes, separately refresh the architecture manifest and
   require its request and import marker to be cleaned.
7. Escalate to live Unity, Play Mode, or device evidence only for facts the
   filesystem bridge cannot establish.

The canonical aggregate source hash sorts entries by ordinal project-relative
path and hashes UTF-8 records in this form:

```text
<path> NUL <1 if present, otherwise 0> NUL <lowercase sha256 or empty> LF
```

Both the C# bridge and Python client lock this format with the same test vector.

## Failure modes and boundaries

- A wrong token, source hash, operation, or schema is stale evidence even when
  its status says `passed`.
- If Unity is closed or busy, the client returns `pending`; it does not claim
  that compilation or tests ran.
- If an active request survives a crash, a new request remains blocked until
  the owning Editor resumes or expires it.
- A closed Editor can leave Asset Import Worker children alive. Before retrying
  after an Editor restart, identify workers for the exact project whose parent
  process no longer exists and terminate only those verified orphans. Two
  Editor generations must never own the same project Asset Database.
- `AssetDatabase.Refresh(ForceSynchronousImport)` plus an artifact quiet period
  does not guarantee that every changed request-bound `MonoScript` artifact was
  published. The observed failure compiled and reloaded the new assembly, then
  entered Test Runner while a worker imported the script artifact. Import each
  eligible declared source with `ForceUpdate | ForceSynchronousImport`, then
  apply the compilation, reload, and artifact-version quiet gate.
- Test Runner callbacks do not expose the run identifier on each callback.
  Avoid concurrent manual Test Runner work and verify the requested assembly
  tree at `RunStarted`.
- Assembly-level `PrebuildSetup` attributes are collected from every loaded
  assembly that references Unity Test Runner, independently of the selected
  test-name filter. A focused module request can therefore be blocked before
  `RunStarted` by setup owned by an unrelated package. Treat a log that stops
  at `Executing IPrebuildSetup` with zero executed tests as runner-boundary
  evidence, not as a module test failure or pass.
- Passive Editor initialization must not start asynchronous Package Manager
  requests on every domain reload. Package discovery used by background
  prompts reads Unity's registered-package snapshot; explicit Package Setup
  actions remain the sole owners of List, Search, Resolve, and Add requests.
  This prevents an automatic package request from overlapping compilation or
  Test Runner setup, but it does not bypass setup owned by installed packages.
- An Edit Mode test that enters Play Mode can complete and persist NUnit XML
  after its bridge callback instance is lost during domain reload. The bridge
  then expires the outer request even though the exact test passed. Require the
  current exact XML evidence described above and keep the bridge timeout
  visible as a separate tool result.
- `EnterPlayMode` can restore the Editor's already-open startup scene. A test
  must reuse its loaded bootstrap owner and load the startup scene only when no
  valid loaded owner exists; unconditional loading can create duplicate
  bootstrap lifecycles and invalidate the proof.
- A nested DTO property can shadow an outer protocol constant. Constructors
  must assign `UnityAutomationProtocol.SchemaVersion` explicitly; assigning
  the unqualified instance property produced schema `0` and was correctly
  rejected during initial validation.
- Edit Mode compilation and tests do not prove runtime lifecycle, scene state,
  rendering, input, target-device timing, allocation, or platform SDK behavior.
- The bridge reports compiler diagnostics produced during its observed
  compilation cycle. Existing Editor Console history remains a separate live
  evidence surface.
- Compact client output reduces protocol and review overhead, not Unity import,
  compilation, domain reload, or Test Runner time. C# and assembly-definition
  changes still incur those Editor-owned costs.

## Validation evidence

Verified in the main project on 2026-08-22 with Unity `6000.3.12f1` and Unity
Test Framework `1.6.0`:

- Python protocol/client suite: 7/7 passed.
- Temporary production-and-test compiler gate: 0 errors, 0 warnings.
- Unity bridge terminal result: matching schema 1, token, operation, and source
  hash; 0 compiler errors, 0 compiler warnings.
- Requested Editor test assembly was present in Unity assembly discovery.
- Focused Unity Edit Mode suite: 14/14 passed, with NUnit XML emitted.
- A real application startup-and-shutdown proof passed 1/1 through Bootstrap,
  Splash, Loading, Persistent, and Menu, then released Menu and Persistent.
  Its exact current NUnit XML was saved after the request began; the outer
  bridge request separately timed out because Play Mode domain reload removed
  the callback owner.
- The grouped bridge run completed in about 33 seconds. The recorded Unity
  refresh and domain reload took about 8.984 seconds, while the focused tests
  took about 1.094 seconds. Its raw result was 11,033 bytes and listed 230
  discovered assemblies, which justified compact default output without
  claiming a Unity execution-time improvement.
- Architecture Doctor: 9/9, fresh manifest.
- Architecture evaluation: 6/6.
- Unity architecture skill suite: 86/86.

The first Unity run intentionally exposed and recorded the nested schema
shadowing failure before the corrected terminal result passed. This promotes
the procedure from hypothesis to a project-verified reusable pattern.

The freshness gate was revalidated on 2026-08-27 after a real stalled
connectivity fixture exposed delayed `MonoScript` artifact publication:

- the request-bound source import used `ForceUpdate | ForceSynchronousImport`;
- the automation gate fixture passed 5/5 at source hash
  `06b7034e303cdb6e6955e4730bd1173cae1cc2cf0c413d5b54b1463e56459c17`
  (request `79c213819a5f4fd5aa7d9562fa683caa`);
- the connectivity fixture passed 3/3 at source hash
  `580ff887b58367027d43d294716372c51afb5372bc2ad982bd1efa0591c3c550`
  (request `e3a65548da204e649442d5494889125d`);
- the five-fixture connectivity integration group passed 20/20 at source hash
  `44ec62244a05664e49b01b23115ed988d909e986084d19ea26a57dfd343b0c90`
  (request `9f1b80b283cb4a4b8fd0249d8ec5e7f1`).

All three terminal results reported zero compiler errors, zero warnings, no
failed, skipped, or inconclusive tests, and emitted exact NUnit XML.

On 2026-08-29, a separate Advertising verification run established a new
runner boundary. Three current-source requests imported and compiled the
requested assembly, then stopped before the first selected test while Unity
executed the assembly-level
`Unity.PerformanceTesting.Editor.TestRunBuilder` prebuild callback. Removing
automatic Package Manager List requests from the passive missing-dependency
prompt eliminated the independent 60-second Package Setup timeout after a
clean restart, and the affected Package Management and Advertising generated
projects compiled with zero errors and warnings. The Performance callback
still blocked test execution, so this evidence validates the package-discovery
lifecycle fix only; it does not validate the Advertising fixtures or the Test
Runner boundary.

A bounded package-ownership A/B test then removed the unused direct
Performance Testing declaration and allowed Unity Package Manager to resolve
the transitive graph. Unity selected `3.2.0` at depth 2 rather than the
Collections minimum `3.0.3`. Request
`daa28268a4224f81ae1a3dc207f14d32` compiled the requested Advertising test
assembly with zero diagnostics at source hash
`2b7f03572c3222738a4a9d75fa0cc9defc92e2af9f1d7de9c617026234abd02d`,
then stopped in `awaitingReload` before Test Runner started. Its terminal
watchdog result contains zero tests and no NUnit XML. The package graph was
restored to the direct `3.2.1` declaration and verified after a clean restart.
This A/B run is domain-reload evidence only; it neither confirms nor refutes
the Performance prebuild callback as the later runner blocker.

A temporary, project-owned prebuild probe then narrowed the earlier boundary.
The probe assembly and its `Unity.PerformanceTesting` reference compiled with
zero diagnostics, but Unity stopped after the forced synchronous recompile at
`Begin MonoManager ReloadAssembly`; the probe's `[InitializeOnLoad]` entry point
never ran and no probe checkpoint file was created. After a clean Editor
restart, watchdog request `2876e8f0a4434226bb5ae3e2dbae056e` at source hash
`02e87d02734666774c6483db64ffb053d83f3eda20b51e670c1d3e08f0f3b9ec`
was recorded as timed out with zero compiler diagnostics and zero tests. The
temporary source, `.meta`, assembly reference, and checkpoint were removed,
and the direct Performance Testing `3.2.1` package graph was restored.

This proves that the current repeatable automation failure occurs before the
Performance prebuild probe can initialize: at the bridge's forced compilation
and domain-reload handoff. The nearby Editor log message about disposing an
already disposed `CancellationTokenSource` is correlated evidence, not a
proven cause. The Performance `TestRunBuilder` callback remains a possible
later runner boundary after the reload handoff is repaired; no zero-test result
is behavioral validation.

## Project-specific assumptions

The current bridge assembly depends on the installed
`com.unity.test-framework@1.6.0` Editor and Engine Test Runner assemblies. A
consumer that extracts this bridge must declare that package dependency and
retain the Editor-only boundary. The project currently keeps architecture
manifest export in `Game.Editor`; filesystem compile/test evidence and
architecture manifest evidence therefore remain two coordinated protocols.
