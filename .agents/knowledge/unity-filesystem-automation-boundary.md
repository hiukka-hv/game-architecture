---
knowledgeType: standard
topics: unity automation, source import, compilation, edit mode tests
scope: project filesystem automation bridge
claimState: verified
confidence: high
verifiedAt: 2026-09-23
evidence: historical bridge tests and incident history; September 23 fixture opt-in gate passed 10 focused cases with current-source Unity evidence below
freshness: version-bound
invalidatedBy: changed bridge protocol, Unity version, Test Framework version, or package graph
---

# Unity Filesystem Automation Boundary

## When to use

Read this operational guide before using or changing the filesystem bridge for
Unity import, compiler, assembly-discovery, or focused Edit Mode test evidence.
Read the separate
[incident history](unity-filesystem-automation-incident-history.md) only when a
failure resembles a recorded import, domain-reload, package, or Test Runner
boundary, or when the dated validation evidence is required.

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
- The active request is persisted before request-bound Unity asset paths are
  queued with `ForceUpdate` and the project refresh begins. Import, compilation,
  and domain reload then follow Unity's asynchronous lifecycle before the
  bridge observes the quiet period. A source compilation alone is insufficient
  freshness evidence because a `MonoScript` artifact can still be queued on an
  Asset Import Worker.
- The initial protocol supports focused Edit Mode tests only and must not run
  concurrently with a manual Test Runner session.
- `unity-test-runner` remains the default and owns Unity-specific lifecycle.
  `nunit-contract` is an explicit, version-bound backend for exact plain NUnit
  fixtures only; it never activates as an automatic fallback.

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

   Add `--runner nunit-contract` and at least one exact fully qualified
   `--test-name` only after verifying that the fixture does not use
   `[UnityTest]`, `IEnumerator`, Unity setup or teardown, prebuild or post-build
   setup, Play Mode requirements, apartment requirements, or parallel/thread
  semantics. The direct backend rejects those contracts before execution.
   Each exact fixture must also declare exactly one direct
   `[Property("UnityArchitect.NUnitContract", "ContextFree")]` after reviewing
   its tests, setup, teardown and called code. Inherited, assembly-wide and
   method-only declarations do not opt a fixture in. Existing Unity exclusions
   still apply. Unknown compatibility uses `unity-test-runner`; do not annotate
   fixtures in bulk or change runtime threading to make the alternate host pass.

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
- The earlier synchronous import path could stop inside the bridge update
  callback at `Begin MonoManager ReloadAssembly`. Persisting the next stage
  first and using `ForceUpdate` without `ForceSynchronousImport` lets Unity own
  the import and reload handoff. Keep the compilation, reload, and
  artifact-version quiet gate; do not reintroduce a synchronous Asset Database
  call from the bridge callback.
- Test Runner callbacks do not expose the run identifier on each callback.
  Avoid concurrent manual Test Runner work and verify the requested assembly
  tree at `RunStarted`.
- Assembly-level `PrebuildSetup` attributes are collected from every loaded
  assembly that references Unity Test Runner, independently of the selected
  test-name filter. A focused module request can therefore be blocked before
  `RunStarted` by setup owned by an unrelated package. Treat a log that stops
  at `Executing IPrebuildSetup` with zero executed tests as runner-boundary
  evidence, not as a module test failure or pass.
- Historical API runs with Performance Testing direct `3.2.1` and transitive
  `3.2.0` timed out without the requested NUnit evidence. The isolated September
  22 probe completed every Setup step and the actual `Setup()` on `3.2.1`;
  the earlier claim that these calls inherently block is not established.
  A final prebuild log line or missing callback is insufficient to locate the
  stalled stage. Observe the actual runner stages and domain-reload callback
  lifecycle before attributing cause. The package downgrade and synchronous
  runner experiments did not establish workarounds; do not repeat them
  unchanged. Bound experiments and stop only the owned validation process.
- The explicit `nunit-contract` backend bypasses Unity Test Runner's global
  prebuild pipeline while retaining NUnit fixture construction, setup,
  teardown, filtering, result aggregation, and XML. It executes selected work
  on the Unity main thread with the synchronization context temporarily
  detached so pending `Task` continuations cannot deadlock the Editor. Unity
  object access after an asynchronously incomplete await is outside this
  contract and requires Unity Test Runner lifecycle instead. Context-dependent
  Task-to-UniTask conversion can fail before any tested cleanup runs, even for
  a plain `[Test]`. A backend incompatibility is not a product assertion failure.
- Direct contract execution can expose real assertion failures that the blocked
  Unity Test Runner never reached. Treat a nonzero result as module evidence,
  not as proof that the alternate backend changed product behavior. Under the
  embedded NUnit 3.5 semantics, `Assert.ThrowsAsync<T>` requires the exact
  exception type; use the project's direct-await and narrow-catch convention
  when the contract accepts cancellation subclasses.
- Passive Editor initialization must not start asynchronous Package Manager
  requests on every domain reload. Package discovery used by background
  prompts reads Unity's registered-package snapshot; explicit Package Setup
  actions remain the sole owners of List, Search, Resolve, and Add requests.
  This prevents an automatic package request from overlapping compilation or
  Test Runner setup, but it does not bypass setup owned by installed packages.
- The bridge reattaches the callback for a persisted `testing` request during
  Editor initialization after domain reload, without calling Execute again.
  Discovery presence, count, and missing assemblies persist with the request;
  callback-local state must not determine success after a reload. Compilation
  callbacks only advance an active compilation stage, so later reloads cannot
  overwrite a running test. Terminal results recheck the bound source identity.
  The September 22 Gameplay fixture returned all four results through this
  path, including three failures, and cleaned its request markers. This verifies
  result delivery for that lifecycle, not success of the Gameplay tests.
  For older bridge versions or future callback-loss regressions, retain the
  fresh exact XML recovery procedure above and disclose any outer timeout.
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

## Fixture opt-in validation (2026-09-23)

The approved fixture opt-in gate rejects missing, wrong, duplicate, inherited
and method-only declarations. Declared fixtures using UnityTest or coroutine
methods remain rejected. The declaration records reviewer intent; it cannot
prove compatibility of transitive calls or prevent a false declaration.

One Unity batch session executed the exact fixture
`UnityArchitect.Platforms.Unity.Automation.Editor.Tests.UnityAutomationNUnitContractRunnerTests`
through `nunit-contract`: 10/10 passed, none skipped or inconclusive, and zero
compiler errors or warnings. Both required Automation assemblies were verified.
Request `baaef724f956450185918e3dcc3d40f4` bound source hash
`80af77ce63848ccd14f660f5f40d2cd9919e852f4d5a4c5bc38db8598532ec14`.
The client also passed its 12 existing Python tests; affected C# assemblies
compiled locally. This establishes the eligibility fixture on the owning host,
not Scene cleanup behavior, compatibility of other fixtures, or recovery of
Unity Test Runner's separate prebuild pipeline.

## Historical evidence

Detailed dated validation runs, request identities, source hashes, and incident
investigations are retained in the
[Unity Filesystem Automation Incident History](unity-filesystem-automation-incident-history.md).
Historical results explain the current boundary but do not establish freshness
for changed source, a new Editor session, or a later package graph.

## Project-specific assumptions

The current bridge assembly depends on the installed
`com.unity.test-framework@1.6.0` Editor and Engine Test Runner assemblies and
`com.unity.ext.nunit@2.0.5`. The direct backend uses public NUnit execution
types from that version's low-level `Internal` namespace, so a Unity or NUnit
package upgrade invalidates its evidence and requires the Automation fixtures
to run again. A consumer that extracts this bridge must declare those package
dependencies and retain the Editor-only boundary. The project currently keeps
architecture manifest export in `Game.Editor`; filesystem compile/test
evidence and architecture manifest evidence therefore remain two coordinated
protocols. Historical Unity Test Runner timeouts remain unresolved; the isolated
prebuild probe does not validate the full runner. Exact compatible fixtures can
use the explicit direct backend, but Unity lifecycle tests cannot use it as a
substitute for the missing runtime evidence.
