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
5. Preserve the NUnit XML path when full per-test evidence is useful.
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
- Test Runner callbacks do not expose the run identifier on each callback.
  Avoid concurrent manual Test Runner work and verify the requested assembly
  tree at `RunStarted`.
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

## Project-specific assumptions

The current bridge assembly depends on the installed
`com.unity.test-framework@1.6.0` Editor and Engine Test Runner assemblies. A
consumer that extracts this bridge must declare that package dependency and
retain the Editor-only boundary. The project currently keeps architecture
manifest export in `Game.Editor`; filesystem compile/test evidence and
architecture manifest evidence therefore remain two coordinated protocols.
