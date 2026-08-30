# Unity Architect Optimizer

Unity Architect Optimizer is an Editor-only, profile-driven workflow for
reducing imported asset cost and build size without hiding quality tradeoffs.
It discovers the current Unity version and configured build target at runtime;
Android and iOS are supported platform descriptors, not hard-coded product
limits.

## First use

1. Open `Tools > Unity Architect > Optimizer`.
2. Create or select an `OptimizationProjectConfig`.
3. Choose the default profile and enable import automation only after reviewing
   its texture and audio policy.
4. Select **Analyze Project**. Analysis is explicit and snapshot-driven; the
   window never scans the project during repaint.
5. Review the Optimization Plan. Only changes classified as **Safe** can be
   applied by **Apply Safe Changes**. Quality-sensitive changes remain review
   or manual work.
6. Use Change History to restore the latest importer snapshot if required.

## Default policy

The supplied Balanced, Size Focused, and Visual Quality profiles use Unity's
automatic target texture format instead of assuming one GPU format works on
every device. They configure compressed textures and Vorbis audio defaults,
while platform-specific format choices remain editable data. The default
import hook is inactive until a config is selected by the Optimizer window.

`OptimizationRuleResolver` applies path rules from most specific to least
specific, then falls back to the selected profile. Exclusion rules always win.
Import processing is deterministic and versioned through
`AssetPostprocessor.GetVersion()`.

## Evidence and limits

Findings label numbers as Calculated, Estimated, or Measured. Source-file size
and importer state are calculated from the project snapshot. Runtime memory and
potential savings are estimates. BuildReport totals are measured build output
when a current report exists. Compilation or estimates are never presented as
device performance proof.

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
- https://docs.unity3d.com/ScriptReference/Build.Reporting.BuildReport.html
- https://docs.unity3d.com/Manual/ReducingFilesize.html

## Adoption status

This module is a configured Editor workflow with no external package
dependency and no runtime registration. Importer changes are local project
authoring changes. Platform store settings, native SDK setup, runtime profiling,
and device validation remain explicit manual boundaries.
