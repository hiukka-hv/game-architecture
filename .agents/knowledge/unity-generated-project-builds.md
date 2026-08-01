# Unity-Generated Project Builds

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

## Failure modes and boundaries

- Parallel top-level builds can race while compiling the same referenced
  assembly under `Temp/obj`.
- A successful retry does not justify ignoring real warnings or errors from the
  sequential build.
- Parallel compilation is safe only when intermediate and output directories
  are isolated, which Unity's generated projects do not currently guarantee.

## Validation evidence

Concurrent builds of the Logging, Localization, Feature Flags, and Game Editor
projects failed on locked shared outputs. Sequential `dotnet build --no-restore
-m:1` runs then compiled all four projects successfully with zero errors.

## Project-specific assumptions

This repository's generated projects write under the shared `Temp/obj` and
`Temp/bin` roots. Projects with customized isolated build paths must verify the
behavior independently.
