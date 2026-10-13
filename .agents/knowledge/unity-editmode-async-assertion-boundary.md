---
knowledgeType: reusable-pattern
topics: unity tests, async, nunit, synchronization context
scope: Unity Test Framework 1.6.0 and customized NUnit 2.0.5
claimState: mixed
confidence: medium
verifiedAt: 2026-10-14
evidence: recorded package inspection and exact Unity request; metadata reconciliation, original run date unspecified
freshness: version-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Unity Edit Mode Async Assertion Boundary

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Problem and Context

The project uses `com.unity.ext.nunit` 2.0.5, a Unity-customized package based
on NUnit 3.5. Its public `Assert.CatchAsync` overloads return an exception
synchronously rather than a `Task`.

During Core contract-test validation, an async Edit Mode test that wrapped a
pending shutdown task in `Assert.CatchAsync` did not complete after caller
cancellation. A later connectivity fixture reproduced the same boundary with
`Assert.ThrowsAsync` inside a `[UnityTest]`: NUnit synchronously waited while
the completion needed Unity's synchronization context, blocking the frame that
would finish the operation. Both contracts completed when the tests directly
awaited the task, captured the exception with `try`/`catch`, and asserted its
observable properties.

## Invariant

An async Edit Mode test must not introduce a synchronous assertion boundary
around work that is still pending and may need the Unity test runner's
synchronization context to complete.

## Reusable Procedure

For expected exceptions from pending async work in this project:

1. Use an async `Task` test when the operation does not need Unity frames. Use
   `[UnityTest]` with a returned coroutine when the contract is tied to Unity's
   synchronization context or frame progression.
2. Await the pending operation directly; do not place `Assert.CatchAsync` or
   `Assert.ThrowsAsync` around it.
3. Capture the expected exception with a narrow `try`/`catch` block.
4. Assert the exception type and contract-specific data, such as its
   `CancellationToken` or message.
5. Keep deterministic cleanup in `finally` so a failed assertion cannot leave
   shared lifecycle work incomplete.
6. Retain a bounded test timeout to turn future runner stalls into actionable
   failures.

## Failure Modes and Boundaries

- A broad `catch` can hide the wrong failure. Catch the expected exception type
  and assert the properties that define the contract.
- This record does not claim that every `Assert.CatchAsync` or
  `Assert.ThrowsAsync` call deadlocks.
  It records a boundary for pending context-sensitive work under the project's
  current Unity-customized NUnit version.
- NUnit release history notes later synchronization-context improvements in
  NUnit 3.12. Re-evaluate this boundary if Unity changes the embedded NUnit or
  Test Framework implementation.
- Thread-pool-only tasks and tasks that are already complete may not exhibit
  the same behavior; do not generalize the observed stall beyond the tested
  runner boundary.

## Validation Evidence

- `Library/PackageCache/com.unity.ext.nunit@d8c07649098d/package.json` identifies
  version 2.0.5 as based on NUnit 3.5.
- Reflection over the installed `nunit.framework.dll` shows that all six public
  `Assert.CatchAsync` overloads return `Exception` or `TActual`, not `Task`.
- `Assets/UnityArchitect/Foundation/Core/Tests/Editor/ApplicationTests.cs`
  directly awaits caller cancellation and performs deterministic cleanup.
- Unity 6000.3.12f1 with Test Framework 1.6.0 passed all 12 focused Core Edit
  Mode tests after the direct-await form was applied.
- The Application connectivity requirement fixture passed 3/3 after its
  context-sensitive tests used `[UnityTest]` and its cancellation case replaced
  `Assert.ThrowsAsync` with a direct await and narrow
  `OperationCanceledException` catch. The current-source result is request
  `e3a65548da204e649442d5494889125d`, source hash
  `580ff887b58367027d43d294716372c51afb5372bc2ad982bd1efa0591c3c550`.
- Official NUnit release history records improved `SynchronizationContext`
  handling in NUnit 3.12:
  <https://github.com/nunit/nunit/blob/main/CHANGES.md#nunit-312---may-14-2019>.

## Project-Specific Assumptions

This decision applies to the current Unity Test Framework 1.6.0 and Unity's
custom NUnit package 2.0.5. It is a tested project rule, not a universal claim
about current upstream NUnit versions or every Unity runner configuration.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
