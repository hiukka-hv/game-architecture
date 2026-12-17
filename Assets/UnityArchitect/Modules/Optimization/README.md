# Unity Architect Optimizer

Unity Architect Optimizer is an Editor-only, profile-driven workflow for
reducing imported asset cost and build size without hiding quality tradeoffs.
It discovers the current Unity version and configured build target at runtime.
Supported targets come from verified importer adapters rather than fixed
product limits.

## First use

1. Open `Tools > Unity Architect > Optimizer`.
2. Create or select an `OptimizationProjectConfig`. When no config is active and the project holds exactly
   one, it is activated, upgraded and saved when the Editor loads (the window does the same). **Select** shows the active config, or lists the project's configs when
   none is active. The active config is stored in `ProjectSettings/EditorBuildSettings.asset`: commit it.
3. Choose the default profile (Balanced). A config created by the window starts with Import Mode
   **New Assets Only**; older configs keep their mode. Choose Enforce Policy for reimport enforcement
   after reviewing the managed fields. Analyze saves the config asset first.
   Hover a disabled action button to see why it is unavailable.
4. Select **Analyze / Preview Policy**. Analysis is explicit and snapshot-driven; the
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
   policy and its Hz value are selected together when both change; an already
   matching Hz value is protected by the importer fingerprint. Manual Action
   items remain manual.
8. Use Change History to restore the latest importer snapshot if required.

## Verify an optimization

1. Build the intended target with unchanged build settings and detailed reports.
2. Analyze Project, then choose **Use This Build as Baseline** in Size Intelligence.
   The baseline belongs to the open window and is cleared when the window/domain reloads.
3. Review individual importer changes, apply them and inspect visual/audio quality.
4. Rebuild the same target and Analyze again. The tool requires a newer successful
   report and shows both reductions and increases in total build output. Keep build
   settings and unrelated content identical; the delta alone cannot attribute causality.
5. Verify loading, memory and frame time on representative devices. Restore the
   change history if the quality or runtime tradeoff is unacceptable.

Analysis displays cancellable progress between assets; cancellation publishes no
partial snapshot and changes no importers. Individual Unity asset loads remain
synchronous. Findings and plan rows are paginated to bound the rendered list.

## Mobile setup

Each built-in profile writes texture overrides for Android and iOS (`iPhone`) on import and in plans,
whatever build target is open on the machine. Each platform row has a default format plus **Format Rules**, read top
to bottom; the first rule a texture matches sets its format (and Max Size when the rule sets one):

| Profile | Platform | Source <= 256 px | Normal map | Has alpha | Other textures |
| --- | --- | --- | --- | --- | --- |
| Balanced (default) | Android, iOS | ASTC 4x4 | ASTC 4x4 | ASTC 4x4 | ASTC 6x6 · 2048 |
| Size Focused | Android | ASTC 4x4 | ASTC 6x6 | ASTC 6x6 | ASTC 8x8 · 1024 |
| Size Focused | iOS | ASTC 4x4 | ASTC 6x6 | ASTC 6x6 | ASTC 6x6 · 1024 |
| Visual Quality | Android, iOS | ASTC 4x4 | ASTC 4x4 | ASTC 4x4 | ASTC 4x4 · 2048 |
| Music Streaming | Android, iOS | as Balanced; audio Vorbis 0.5, Streaming, no preload, load in background | | | |
| SFX | Android, iOS | as Balanced; audio Vorbis 0.5, Decompress On Load, mono, preload | | | |

Why: Unity's own Android defaults use 6x6 for RGB and 4x4 for RGBA; Arm reports 6x6 usable for normal maps since
astcenc 4.4, with 4x4 as the high-quality choice; and a small texture saves only a few KB with a larger block (a
128 px texture is 16 KB at 4x4 and 4 KB at 8x8) while blurring visibly. The 256 px threshold is this module's choice,
not a Unity figure. These are starting points, not measured results. Tune them per game:

- **Texture Overrides** on a profile: one row per platform with Max Size, Format and Compression Quality.
  Android and iOS can differ. The platform field picks from Unity's importer platforms, and every format must
  be valid for that platform. Untick **Texture Platform Overrides** in Managed Fields to leave overrides alone.
- **Format Rules** on a row: each rule can match a texture type, alpha (Any, With Alpha, Without Alpha) and a
  largest source side (0 = any size), and sets a format and optionally a Max Size (0 = the row's). Add, remove and
  reorder them freely; an empty list makes the row use its one format. Source size and alpha are read from the
  source file before import. Analyze names the rule that chose each format.
- **`OptimizeProfile:<id>` label**: an asset with this label uses that profile wherever it sits. It wins over
  path rules but not over an exclusion or `OptimizeSkip`. Text or flat-color UI that still bands at 4x4 can get a
  profile of its own this way, for example with an uncompressed format.
- **Path Rules**: give UI, text and normal-map folders Visual Quality (8x8 blurs sharp alpha edges). A new config
  starts with audio folder rules that tick **Match Anywhere**, so `Audio/Sfx` matches that folder under any parent:

  | Folder | Profile | Why |
  | --- | --- | --- |
  | `Audio/Music` | Music Streaming | long tracks read from disk; a decoded 3-minute stereo track is about 30 MB |
  | `Audio/Ambience` | Balanced (Compressed In Memory) | loops that play for long, decoded as they play |
  | `Audio/Sfx`, `Audio/UI` | SFX | short, frequent sounds play without decode delay |

  The deepest matched folder wins, whether its rule is a prefix or Match Anywhere. Rename or remove these rules to
  fit the game's folders.
- **Audio clip flags** (Managed Fields **Audio Force To Mono**, **Audio Preload**, **Audio Load In Background**):
  SFX and Music Streaming manage them; Balanced, Size Focused and Visual Quality leave them as they are. Mono halves
  the size of a stereo effect; tick it off on an effect that needs stereo.
- **Decompress Max Seconds** on a profile: Analyze warns about a clip that decompresses on load and runs longer,
  since its decoded copy fills memory for its whole length (SFX: 1 s; 0 turns the check off). Move such a clip to an
  ambience or music folder, or give it an `OptimizeProfile:` label.
- **Sprite Mode**: built-in profiles manage **Texture Sprite Mode**: a sprite imported for the first time with Sprite
  Mode Multiple becomes Single. A sprite already imported keeps its mode even under Enforce Policy, since a switch
  breaks every reference to its sliced parts. Analyze lists a Multiple sheet that holds one sprite as a manual
  action; switch it to Single and relink the references by hand.
- **Player Settings > Android > Texture Compression Formats**: add ETC2 after ASTC so devices without ASTC
  get a compressed fallback instead of decompressed RGBA32.
- **`OptimizeSkip` label**: an asset with this label is left out of import policy and plans, so its
  hand-tuned settings survive Enforce Policy. Analyze lists it as "Skipped by label".

Configs from earlier versions upgrade once when the Editor loads them: built-in profiles without overrides
get the table above, rows of built-in profiles without rules get the default rules, and Music Streaming is added;
custom profiles and rows that already have rules stay unchanged. A config from before the SFX profile gains it,
built-in profiles start managing Sprite Mode and their audio clip flags, and each default audio folder rule is added
unless a rule already ends with that folder. Under New Assets Only this changes only assets imported later; apply a
plan to bring existing assets in line. The upgrade is saved when the Editor loads and on Analyze. Commit the
changed config.
After applying, rebuild, compare in Size Intelligence and check visuals and audio on the lowest target device.

## Import policy

- **Disabled**: Analyze previews existing assets; only Apply Approved mutates them.
- **New Assets Only**: apply defaults only while `AssetImporter.importSettingsMissing`
  is true. Assets supplied with `.meta` files, reimports, and Library rebuilds keep
  their existing settings. Removing a `.meta` also removes that identity/settings.
- **Enforce Policy**: apply managed fields on each import, including config-triggered
  reimports. Review exclusions and affected assets before enabling this mode.

Each profile has **Managed Fields**: checked means Set Value; unchecked means Keep
Existing. Sample Rate manages its policy and Hz together. Read/Write is opt-in. Load Type is an explicit profile value
for both short and long audio. Use separate path rules for music and effects (a new config has them). Force To Mono
and Load In Background are importer-wide, so plans change them on the default settings only.

Analyze and import both use `OptimizationImportPolicy`. Analyze previews default
importer settings even when a platform override exists. It never writes assets;
its findings explain the resolved path rule or default profile. Apply Approved
uses the existing fingerprint, restore and verification transaction. Automatic
import does not create change-history restore points; version-control importer
settings before enabling enforcement. Only the profile's named texture overrides
change; a restore turns an override the plan created back off.
Exclusion rules win even over a more specific non-exclusion rule.

## Default policy

The supplied profiles keep Unity's automatic format in the default texture
settings and set concrete formats only in their named Android and iOS overrides
(see Mobile setup), each validated by Unity for its platform. They configure
compressed textures and Vorbis audio defaults, texture compression quality,
audio quality, and audio sample-rate policy. For other targets, analysis offers
a concrete format only for an importer that already has a target override, and
only when Unity validates that format for the captured target and texture type.
The import hook remains inactive with Import Mode Disabled. Automatic import writes default importer
settings and the profile's named texture overrides (see Mobile setup). It never changes an override the
profile does not name, and never selects a platform from a developer's local active build target.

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
- Texture payload is **Estimated** using Unity graphics-format mip sizes from
  the imported Editor texture. The subtotal covers known texture formats only.
  CPU copies, driver overhead, encoded build size and device memory are separate.
- Encoded audio size and size changes from codec/quality changes remain
  unavailable until measured in a detailed build; quality is not a byte budget.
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

### Upgrading older configs

New projects can ignore this section. Existing profiles retain their legacy
managed fields. The old recommendation-only duration threshold and concrete
target format stay serialized but are hidden from the default-policy Inspector.
Legacy `importAutomationEnabled` assets migrate once: false becomes Disabled and
true becomes Enforce Policy; save migrated configs before analysis or import
automation. The legacy public `ApplyRulesOnImport` getter reports whether an
automatic mode is enabled.

## Adoption status

This module is a configured Editor workflow with no external package
dependency and no runtime registration. Importer changes are local project
authoring changes. Platform store settings, native SDK setup, runtime profiling,
and device validation remain explicit manual boundaries.

### Policy changes and optimization findings

Analysis labels policy differences separately from advisory optimization findings.
Policy changes affect only checked Managed Fields in default import settings;
matching a profile is not evidence of reduced memory or build size. Advisory
findings also flag readable/uncompressed textures and PCM/decompressed audio
when no policy change is required. They never add conflicting plan changes.
Review the asset's role and platform overrides, then measure the result before
changing a profile. No byte savings are inferred from these observations.

Only managed fields are validated for import values. Hidden legacy texture
format and streaming threshold values do not block default import policy.
Enforce Policy may reimport matching existing assets after config saves and
has no automatic restore history. Use version control, or keep automation
Disabled and use Analyze / Apply Approved for an explicit restore point.
Plan Select All selects review changes across every page. Clear Selection
clears all pages; sample-rate policy and Hz stay paired. Stale plans cannot
be approved and config edits discard their selections.

### Configuration selectors

Default Profile and each non-excluded path rule select from the same config's
Profiles list. Labels include the display name and stored ID. Missing IDs remain
visible; empty and duplicate IDs cannot be selected. Excluded rules retain their
profile reference but disable selection because it is not used.

Budget Platform offers `*` and installed build targets supported by the existing
platform resolver. Advanced: Platform ID allows an exact BuildTarget identity
for another machine's target without clearing existing values. Platform budget
IDs are build-target identities, not login-provider platform IDs.

Selection uses serialized changes with Undo. If the config changes while a menu
is open, its stale selection is ignored; reopen the menu against the current list.
