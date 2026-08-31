# Unity Architect Optimizer

Unity Architect Optimizer is an Editor-only, profile-driven workflow for
reducing imported asset cost and build size without hiding quality tradeoffs.
It discovers the current Unity version and configured build target at runtime.
Supported targets come from verified importer adapters rather than fixed
product limits.

## First use

1. Open `Tools > Unity Architect > Optimizer`.
2. Create or select an `OptimizationProjectConfig`.
3. Choose the default profile. Import automation is disabled by default; enable
   it only after reviewing the affected texture and audio policy, then save the
   config asset before analysis.
4. Select **Analyze Project**. Analysis is explicit and snapshot-driven; the
   window never scans the project during repaint.
5. Open **Size Intelligence** to compare calculated source bytes, measured
   Editor native memory, estimated imported size, and measured packed/build
   output. Build measurements apply only when the report target matches the
   active target.
6. Optional: add a generic current-target or `*` fallback size budget in
   **Profiles & Rules**. Each zero value disables that limit. A successful
   detailed build is required before packed texture, audio, or single-asset
   limits can be evaluated.
7. Review the Optimization Plan as individual field diffs. Only changes
   classified as **Safe** can be applied by **Apply Safe Changes**.
   Resolution, compression, format, quality, and sample-rate changes are
   **Review Required** by default. Select only reviewed field differences and
   use **Apply Approved**; the tool creates the same restore point and runs
   the same preflight and verification as Safe apply. Override Sample Rate
   policy and its Hz value are selected as one paired decision. Manual Action
   items remain manual.
8. Use Change History to restore the latest importer snapshot if required.

## Default policy

The supplied Balanced, Size Focused, and Visual Quality profiles use Unity's
automatic target texture format instead of assuming one GPU format works on
every device. They configure compressed textures and Vorbis audio defaults,
texture compression quality, audio quality, and audio sample-rate policy.
Concrete texture formats remain target-specific editable data: analysis can
offer one only for an importer that already has a target override, and only
when Unity validates that format for the captured target and texture type.
The default import hook remains inactive after a config is selected until
automation is explicitly enabled. Automatic import writes default importer
settings only; it never creates or changes a platform override, and never
selects a platform from a developer's local active build target.

The active config reference is stored as a project-owned Editor build-settings
config object rather than a per-user preference. Asset import depends on both
that selection and the config artifact, so team and CI imports use the same
policy when project settings are version controlled.

`OptimizationRuleResolver` applies path rules from most specific to least
specific, then falls back to the selected profile. Exclusion rules always win.
Import processing is deterministic and versioned through
`AssetPostprocessor.GetVersion()`.

## Configuration validation

Profile IDs must be unique, the default profile and every non-excluded rule
reference must exist, and profile fields must be valid Unity importer values.
Rule paths must be rooted at `Assets` or `Assets/` with valid folder segments;
folder matching respects boundaries, so `Assets/UI` does not match
`Assets/UI2`. Analyze Project and import automation both fail closed when the
config is invalid, without changing importers.

## Size evidence and budgets

Size Intelligence keeps separate evidence layers so unlike numbers are never
presented as interchangeable:

- Source file bytes are **Calculated** from files in the project snapshot.
- Editor native memory is **Measured** with Unity's profiler API. A zero result
  is shown as unavailable, and Editor memory is never claimed as device memory.
- Imported texture and audio size fallbacks are **Estimated** from captured
  importer and asset data.
- Per-asset pre-compression packed contribution and total build output are
  **Measured** from a successful Player BuildReport. Packed contribution is
  available only when every packed container exposes asset contents. Unity's
  `PackedAssetInfo.packedSize` is measured before archive compression, so it is
  not presented as download or installed size.

The build postprocessor stores the last successful report for each discovered
BuildTarget under `Library/UnityArchitect/Optimization/SizeReports`. A failed
build never replaces that evidence, AssetBundle reports are not accepted as
Player output, and a report for another target never evaluates the active
target's budget. The store is local generated evidence, not a
source-controlled artifact.

Budgets are editable config data keyed by a generic platform ID. An exact ID
wins over the `*` wildcard, including when the exact entry contains only zeros
to disable inherited limits. Total build, mapped project texture contribution,
mapped project audio contribution, and single packed-asset limits are entered
in MB, where this tool defines 1 MB as 1,048,576 bytes. Category and
single-asset limits refer to pre-compression packed contribution; use total
build output for an on-disk output budget. The module ships no
invented universal size limit; teams choose thresholds from product and device
requirements. Exceeding a budget creates a measured Manual Action finding and
never changes quality settings automatically.

## Apply and restore safety

Plans contain immutable field-level expected and desired values, the config
fingerprint, target descriptor, asset GUID, path, and importer-state
fingerprint captured during analysis. Apply rejects the entire plan before its
first write if any of those facts drift.

Before mutation, the tool captures every affected importer into a schema-
versioned restore point under `Library/UnityArchitect/Optimization`. Apply is a
verified compensating transaction: it writes each affected importer once,
reimports it, verifies every desired field, and restores all captured states if
any write or verification fails. Restore performs the same full preflight and
verification. This protects Editor authoring work; the `Library` history is not
a source-controlled backup.

Prepared points from an interrupted apply, or an apply whose rollback could not
finish, remain visible as recovery points. Recovery proceeds only while every
targeted field still matches either its captured before-value or after-value;
unrelated importer fields are preserved.

## Evidence and limits

Findings label numbers as Calculated, Estimated, or Measured. Source-file size
and importer state are calculated from the project snapshot. Editor native
memory is measured Editor evidence, importer-derived size is estimated, and
matching BuildReport totals and packed contents are measured build evidence.
Missing evidence is displayed as unavailable. None of these numbers, and no
successful compilation, is presented as device performance proof.

The evidence catalog records the documentation URL, applicability, and review
date used by the built-in rules. Defaults follow Unity guidance that Read/Write
keeps an additional CPU copy, platform texture overrides require the override
flag, audio quality is a 0-1 compression control, and BuildReport exposes
packed/build output data. Revalidate visual quality, load latency, memory, and
frame time on representative target devices before shipping.

Primary references:

- https://docs.unity3d.com/ScriptReference/TextureImporter.html
- https://docs.unity3d.com/ScriptReference/TextureImporterPlatformSettings.html
- https://docs.unity3d.com/ScriptReference/AudioImporterSampleSettings.html
- https://docs.unity3d.com/ScriptReference/AssetPostprocessor.html
- https://docs.unity3d.com/ScriptReference/EditorBuildSettings.html
- https://docs.unity3d.com/ScriptReference/AssetImporters.AssetImportContext.html
- https://docs.unity3d.com/ScriptReference/Build.Reporting.BuildReport.html
- https://docs.unity3d.com/ScriptReference/Build.Reporting.BuildReport-packedAssets.html
- https://docs.unity3d.com/ScriptReference/Build.Reporting.PackedAssets.html
- https://docs.unity3d.com/ScriptReference/Build.Reporting.PackedAssetInfo.html
- https://docs.unity3d.com/ScriptReference/Build.Reporting.BuildSummary-totalSize.html
- https://docs.unity3d.com/ScriptReference/Build.IPostprocessBuildWithReport.html
- https://docs.unity3d.com/ScriptReference/Profiling.Profiler.GetRuntimeMemorySizeLong.html
- https://docs.unity3d.com/Manual/ReducingFilesize.html

## Compatibility

The module targets Unity 2021.3 LTS or newer. It discovers Unity and active
target capabilities at runtime instead of embedding a Unity version or mobile
platform policy. Validate importer output, build size, quality, loading, and
runtime performance with the Editor and target devices used by your project.

## Adoption status

This module is a configured Editor workflow with no external package
dependency and no runtime registration. Importer changes are local project
authoring changes. Platform store settings, native SDK setup, runtime profiling,
and device validation remain explicit manual boundaries.
