---
knowledgeType: investigation
topics: unity automation, domain reload, test runner, advertising
scope: project filesystem automation incidents
claimState: mixed
confidence: medium
verifiedAt: 2026-08-29
evidence: dated request ids, source hashes, compiler results, and exact NUnit outcomes in this record
freshness: source-bound
invalidatedBy: changed source hash, Unity version, package graph, bridge protocol, or Editor state
---

# Unity Filesystem Automation Incident History

## When to use

Read this record only when diagnosing a filesystem-bridge failure that resembles
a recorded import, schema, domain-reload, package, or Test Runner boundary, or
when the dated validation evidence is required. Use the
[operational boundary](unity-filesystem-automation-boundary.md) for the current
contract and normal procedure.

## Evidence boundary

These results are tied to their recorded source hashes, requests, Unity version,
package graph, and Editor state. They explain why the operational boundary
exists but do not prove that later source, a new Editor session, or a changed
package graph is current or valid. A zero-test or timed-out result is never
behavioral validation.

## Initial bridge validation — 2026-08-22

Verified in the main project with Unity `6000.3.12f1` and Unity Test Framework
`1.6.0`:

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
shadowing failure before the corrected terminal result passed. This promoted
the procedure from hypothesis to a project-verified reusable pattern.

## Request-bound source import — 2026-08-27

The freshness gate was revalidated after a real stalled connectivity fixture
exposed delayed `MonoScript` artifact publication:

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

## Advertising runner boundary — 2026-08-29

A separate Advertising verification run established a new runner boundary.
Three current-source requests imported and compiled the requested assembly,
then stopped before the first selected test while Unity executed the
assembly-level `Unity.PerformanceTesting.Editor.TestRunBuilder` prebuild
callback. Removing automatic Package Manager List requests from the passive
missing-dependency prompt eliminated the independent 60-second Package Setup
timeout after a clean restart, and the affected Package Management and
Advertising generated projects compiled with zero errors and warnings.

The Performance callback still blocked test execution, so this evidence
validates the package-discovery lifecycle fix only; it does not validate the
Advertising fixtures or the Test Runner boundary.

### Package-ownership A/B test

A bounded A/B test removed the unused direct Performance Testing declaration
and allowed Unity Package Manager to resolve the transitive graph. Unity
selected `3.2.0` at depth 2 rather than the Collections minimum `3.0.3`.
Request `daa28268a4224f81ae1a3dc207f14d32` compiled the requested Advertising
test assembly with zero diagnostics at source hash
`2b7f03572c3222738a4a9d75fa0cc9defc92e2af9f1d7de9c617026234abd02d`,
then stopped in `awaitingReload` before Test Runner started. Its terminal
watchdog result contains zero tests and no NUnit XML.

The package graph was restored to the direct `3.2.1` declaration and verified
after a clean restart. This A/B run is domain-reload evidence only; it neither
confirms nor refutes the Performance prebuild callback as the later runner
blocker.

### Prebuild probe

A temporary, project-owned prebuild probe narrowed the earlier boundary. The
probe assembly and its `Unity.PerformanceTesting` reference compiled with zero
diagnostics, but Unity stopped after the forced synchronous recompile at
`Begin MonoManager ReloadAssembly`; the probe's `[InitializeOnLoad]` entry point
never ran and no probe checkpoint file was created.

After a clean Editor restart, watchdog request
`2876e8f0a4434226bb5ae3e2dbae056e` at source hash
`02e87d02734666774c6483db64ffb053d83f3eda20b51e670c1d3e08f0f3b9ec`
was recorded as timed out with zero compiler diagnostics and zero tests. The
temporary source, `.meta`, assembly reference, and checkpoint were removed,
and the direct Performance Testing `3.2.1` package graph was restored.

This proves that the repeatable failure observed in that run occurred before
the Performance prebuild probe could initialize: at the bridge's forced
compilation and domain-reload handoff.

## Asynchronous handoff and confirmed prebuild boundary — 2026-09-03

The project-owned repair persisted `awaitingCompilation` before Asset Database
work and removed `ForceSynchronousImport` from request-bound imports and the
following refresh. The Automation client suite passed 9/9, bounded authoring
validation reported zero issues, and five affected Automation and Advertising
generated projects built sequentially with zero errors and warnings.

Bridge request `e8c7846a99734c138d5440dcd4169f18` bound the repair and four
Advertising fixtures to source hash
`2052d6d1e7d5eedbefcdc2c2092f10486b8122513cd03f4e24a7e4c532582630`.
It imported and compiled with zero diagnostics, survived domain reload, and
reached the `testing` stage with test-run id
`3d612451-a1a7-4b32-839d-ca031c692003`. This verifies the asynchronous reload
handoff that the earlier prebuild probe could not cross.

The Editor then became unresponsive before producing NUnit XML. A separate
bounded Unity command-line run used the documented synchronous Edit Mode option
and the same five fixture groups. It also timed out with no result. Its final
log entry was `Executing IPrebuildSetup for:
Unity.PerformanceTesting.Editor.TestRunBuilder`. The validation process and its
workers were terminated by the owning timeout, and no Unity process for the
project remained.

The asynchronous repair is therefore validated for import, compilation, and
reload handoff. Synchronous execution is not a workaround. Campaign 5B1 remains
behaviorally unverified because both routes stop in the package-owned global
prebuild step before any selected fixture produces a result.

## Explicit NUnit contract backend — 2026-09-03

The project added an opt-in `nunit-contract` backend while preserving
`unity-test-runner` as the default. The backend requires exact fixture names,
rejects Unity-specific lifecycle and threading attributes, runs NUnit work
directly on the Unity main thread with a detached synchronization context, and
emits one aggregate NUnit XML result. It does not invoke Unity Test Runner's
package-wide prebuild pipeline.

The first complete direct execution, request
`64990fda31aa437c94cdffef951a8f9b` at source hash
`661bda72dd7d857a5b140fa8b6ec830232d601ed4fb50cd6f2ea6b00fe0a130c`,
discovered all 28 selected Advertising tests and returned XML in 0.742 seconds.
It proved the prebuild bypass, but five simulation tests failed because NUnit's
normal runner dispatched them away from Unity's main thread. A bounded
main-thread prototype then blocked on the Unity synchronization context before
the first result and was terminated by its owner; its active request was
removed only after matching token and source hash.

The corrected main-thread execution detached the synchronization context only
for the bounded NUnit work item. Current-source request
`764bf713edb543dca64960f368a87760` at source hash
`f168faae0613f4514dd55a22e66b4fe1f17d44c321d70a25a17f24271daf617f`
discovered 28 tests, verified all five required assemblies, reported zero
compiler diagnostics, emitted exact NUnit XML, and completed the test body in
0.176 seconds. All five simulation-provider tests passed. The terminal result
was 26 passed, 2 failed, 0 skipped, and 0 inconclusive.

Both remaining failures are exact exception-type assertions in
`InitializeAsync_WhenCallerCancels_OwnedInitializationContinues` and
`ShowAsync_WhenCallerCancels_ProviderCompletionRetainsOwnership`. The observed
exception is `TaskCanceledException`, which derives from the expected
`OperationCanceledException`; NUnit 3.5 `Assert.ThrowsAsync<T>` requires the
exact type. This is current behavioral evidence and not a runner hang. The
existing project rule is to directly await pending cancellation, catch
`OperationCanceledException` narrowly, and assert the contract properties.
Advertising test edits were outside this Work Order, so Campaign 5B1 remains
incomplete pending a separately approved correction and one rerun.

The approved correction first ran as request
`4681af2ded674955800623ca35dfbce2` at source hash
`9183c0c76cfc303e3b0b2a4481434d696af848c95c04dfba177c6cc432f54e76`.
It passed 27/28 tests and showed that a fixed `200`-yield poll could finish
before the owned `ShowCompleted` callback. The test then awaited an explicit
`TaskCompletionSource<AdvertisingShowResult>` completed by that event and kept
a bounded NUnit timeout; no runtime delay or Advertising implementation change
was introduced.

Final request `701ec81908474609a5e1d09d5514e1ba` at source hash
`883a6b1fddf4c27a226b30da752093bba67483a564614664ac78673c13e1a964`
reported zero compiler diagnostics, discovered and passed all 28 selected
Advertising tests, emitted exact NUnit XML, and completed the test body in
0.165 seconds with zero failed, skipped, or inconclusive tests. This closes the
Campaign 5B1 local test-execution blocker while retaining Unity Test Runner as
the default for fixtures that require Unity lifecycle support.

The Automation self-check then passed 14/14 with request
`7efc29bb31b3400d8daf0880410de764` at source hash
`351847d685927be23034092d1cccb577a142ff56b257d14455a4e700667cf08a`.
It covered protocol compatibility, direct-runner rejection policy, and the
asynchronous import plan with zero failed, skipped, or inconclusive tests and
exact NUnit XML. The Python client suite passed 12/12, bounded authoring
validation reported zero issues, and affected generated projects built
sequentially with zero errors and warnings.

## Hypotheses

- The nearby Editor log message about disposing an already disposed
  `CancellationTokenSource` may be related, but it is not a proven cause. It
  requires a reproducible run with evidence that binds the message to the
  failed reload handoff.
- The exact call inside `TestRunBuilder.Setup` that blocks the Unity main thread
  is not yet isolated. The callback boundary is verified; attributing it to
  package enumeration, player settings, persistence, or another individual
  call remains a hypothesis until a bounded probe identifies that call.
