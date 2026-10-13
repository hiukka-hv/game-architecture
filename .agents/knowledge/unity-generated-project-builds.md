---
knowledgeType: reusable-pattern
topics: unity compilation, msbuild, file locks
scope: shared Unity-generated intermediate and output paths
claimState: mixed
confidence: medium
verifiedAt: 2026-10-14
evidence: recorded parallel failures and sequential builds; metadata reconciliation, original run date unspecified
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Unity-Generated Project Builds

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Problem and context

Several affected Unity-generated `.csproj` files were compiled concurrently.
Their dependency graphs rebuilt the same assemblies into shared `Temp/obj`
paths, causing `CS2012`, `MSB3101`, and source-link file lock failures even
though the C# sources were valid.

## Invariant

Treat Unity-generated project files as views over one shared build workspace.
Compile affected assemblies sequentially unless every build has isolated
intermediate and output paths.

## Reusable procedure

1. Let the owning Unity Editor finish importing new or changed `.asmdef` files.
2. Confirm that the expected generated `.csproj` files exist.
3. Restore missing NuGet assets when a new project reports `NETSDK1004`.
4. Build affected projects one at a time with MSBuild limited to one worker.
5. Distinguish file-lock failures from compiler diagnostics; retry sequentially
   before changing source code.
6. If `CS2001` names a source path that no longer exists, verify whether the
   generated project is stale and whether the current owning assembly already
   contains the moved source. Regenerate through the owning Unity Editor; do
   not recreate obsolete paths to satisfy a stale project file.
7. After CLI validation finishes, check for retained MSBuild/compiler-server
   processes before measuring Unity import or domain reload. When no other
   build is active, run `dotnet build-server shutdown` to release the servers.

## Failure modes and boundaries

- Parallel top-level builds can race while compiling the same referenced
  assembly under `Temp/obj`.
- A successful retry does not justify ignoring real warnings or errors from the
  sequential build.
- Parallel compilation is safe only when intermediate and output directories
  are isolated, which Unity's generated projects do not currently guarantee.
- Retained build servers can consume enough CPU and memory to distort Unity
  compile, import, and domain-reload measurements. Do not diagnose Editor code
  from a reload recorded while those validation processes are still active.
- `dotnet build-server shutdown` is cleanup after CLI validation, not a step to
  run while another user or automation build is active.

## Validation evidence

Concurrent builds of the Logging, Localization, Feature Flags, and Game Editor
projects failed on locked shared outputs. Sequential `dotnet build --no-restore
-m:1` runs then compiled all four projects successfully with zero errors.

A later eight-project parallel validation left dozens of MSBuild/compiler
server processes alive, produced shared `Temp/obj` lock errors, and coincided
with a 602-second Unity domain reload. After server shutdown, Unity compiled the
final Audio and Scene Editor sources successfully. The reload profile showed
`ProcessInitializeOnLoadAttributes` at about 2.5 seconds, separating Editor
static initialization from the external build-resource contention.

## Project-specific assumptions

This repository's generated projects write under the shared `Temp/obj` and
`Temp/bin` roots. Projects with customized isolated build paths must verify the
behavior independently.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
