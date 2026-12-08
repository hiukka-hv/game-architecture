# Game Layer Agent Guide

## Scope

These rules apply to all project-owned content under `Assets/Game`.
The repository root `AGENTS.md` still applies; this file owns the closer Game
layer conventions.

## Ownership Model

- Treat `Assets/UnityArchitect` as the reusable architecture product.
- Treat `Assets/Game` as the current project's composition, configuration,
  presentation, and content layer.
- Keep application-shell code organized by lifecycle responsibility under
  `Runtime`: `Bootstrap`, `Flow`, `Persistent`, `Debugging`, `Loading`,
  `Splash`, and `Settings`.
- Keep thin project feature installers under `Runtime/Bootstrap/Installers`.
  Keep bootstrap lifecycle owners and failure handling directly under
  `Runtime/Bootstrap`.
- Keep exactly one `GameApplicationCompositionRoot` in the Bootstrap
  hierarchy. It is the only Game component that derives from
  `UnityApplicationInstaller`.
- Treat `GameFeatureInstaller` components as root-owned composition
  contributions. Declare required ordering with `InstallAfter`; never use
  hierarchy, Inspector, or component order as a dependency.
- For application screens such as Loading and Splash, keep the feature config
  and module at the feature root, execution contracts and services under
  `Flow`, and presenters, binders, views, and presentation contracts under
  `Presentation`.
- Group persistent project adapters under `Runtime/Persistent/<Module>`.
  Mobile-only adapters belong under `Runtime/Persistent/Mobile/<Module>` while
  the shared mobile assembly definition remains at the `Mobile` boundary.
- Mirror the runtime responsibility below the owning test mode, such as
  `Tests/Editor/Bootstrap`. Do not mirror folders that have no tests.
- Put game-specific vertical slices under `Features/<Feature>`.
- Keep an asset used by only one feature inside that feature, including its
  scripts, configs, prefabs, UI, art, audio, scenes, Editor tooling, and tests.
- Promote content out of a feature only after multiple consumers require it
  and a precise project-wide owner such as `Rendering`, `Audio`, or
  `Presentation` exists.
- Do not create catch-all `Common`, `Misc`, `Managers`, or `Helpers` folders.
- Do not create empty placeholder folders. Add a focused subfolder only when
  its owner has matching content.

## Configuration Layout

- Keep application flow assets under `Configs/Flow`, with `Conditions`,
  `Scopes`, and `Steps` as focused children.
- Keep application presentation assets under `Configs/Presentation`.
- Keep the scene catalog and application scene descriptors under
  `Configs/Scenes`.
- Keep project-level service configuration under
  `Configs/Services/<Module>`, even when a module currently owns one asset.
  Stable module paths are part of the reusable-base adoption contract.
- Keep Editor-only configuration under the owning `Editor` folder, never in a
  runtime configuration location.
- Feature-owned configuration belongs to `Features/<Feature>/Configs`, not the
  application-wide service configuration tree.

## Genre Template Consumption

- Never put content in a `Resources` folder and never call `Resources.Load`. Load prefabs, sprites, configs and data
  through `IResourceService` or `IUnityResourceService` from an Addressables group owned by the feature. The one
  exception is `Resources/GameFeatures`, which holds `GameFeatureSet` assets.
- Author UI and prefabs in the Editor. Feature code may instantiate a prefab, bind data and toggle states, but never
  builds a hierarchy (`new GameObject`, `AddComponent`) or saves a prefab it built. Configuration and game data are
  ScriptableObject assets, not JSON.

- Branch rules and the `GameFeatureSet` extension point are in
  `Documentation/Templates.md`. On a `template/*` branch add files only; add an
  extension point on `main` instead of editing a shell scene, prefab or asset.
- Treat Foundation, reusable module, and genre package source as read-only
  while implementing a game. Put product changes under `Assets/Game`.
- Keep one game-owned composition root that selects genre defaults, providers,
  project modules, replacements, and extensions before the application is
  built.
- Customize a template through explicit `Configure`, `Replace`, ordered `Add`,
  or `Decorate` contracts. Do not bypass the owning application or genre flow.
- Put replacement implementations under their real owner, such as
  `Runtime/Loading/Presentation` or `Features/PlayAttempts/Runtime`. Do not
  create generic `Custom` or `Overrides` folders.
- Use project-owned config assets for data changes and Prefab Variants or
  project-owned presenters and views for visual changes. Never edit a package
  config or prefab in place.
- Keep application scenes project-owned and thin. Reusable lifecycle and flow
  behavior belongs in the owning Foundation, module, or genre package.
- Put mechanics, level rules, win and loss conditions, progression, rewards,
  and other product policy in the owning feature. A genre may depend only on
  their narrow contracts and outcomes.
- When a required extension point is absent, first implement a game-owned
  adapter or feature. Change a genre contract only when the extension is
  reusable, preserves defaults, and has package-level validation.
- A feature outside the current assembly directory must join the intended Game
  assembly through an Assembly Definition Reference unless a real boundary
  justifies a dedicated assembly.
## Assembly Ownership

- Runtime Game code must compile into `UnityArchitect.Game`; Editor code into
  `UnityArchitect.Game.Editor`; tests into the applicable Game test assembly.
- Never allow project code to fall back to `Assembly-CSharp` or
  `Assembly-CSharp-Editor`.
- A feature outside the current assembly directory must explicitly join the
  owning assembly through an Assembly Definition Reference, or receive a new
  assembly only when a real dependency, packaging, platform, or test boundary
  justifies it.
- Do not create an assembly merely because a feature folder exists.

## Technical Naming

- Use `PascalCase` with no spaces for project-owned technical folders and asset
  filenames.
- Do not use asset-type prefixes such as `SO_`, `PF_`, `MAT_`, or `SCN_`.
- Name by domain purpose and responsibility: `Config`, `Catalog`, `Defaults`,
  `Provider`, `GameFlowStep`, `GameFlowCondition`, `GameFlowPhaseScope`,
  `Presenter`, or `View` when applicable.
- Use `<Purpose>.unity`, `<Purpose>.prefab`, `<Purpose>.mat`, and
  `<Purpose>.<audio-extension>` for scenes, prefabs, materials, and audio.
- Preserve official product spelling such as `TMP` and `MAX`.
- Addressables addresses are asset file names (see the Resource module
  README), so Addressable file names must be unique. Keep other runtime
  identifiers independent from filenames: lowercase dotted keys for localization, physical Save keys using lowercase
  letters/digits with hyphens or underscores, and
  lowercase snake case for analytics events.

## Unity Identity and Migration

- Move or rename every Unity asset together with its `.meta` file so its GUID
  remains stable.
- Give every newly created Unity asset and folder a unique `.meta` GUID.
- Treat folder or naming reorganization as a dedicated exact change list; do
  not combine it incidentally with feature behavior changes.
- After an approved filesystem batch, refresh Unity once, then verify import,
  compiler diagnostics, focused tests, meta pairs, global GUID uniqueness,
  stale paths, architecture manifest freshness, and marker cleanup.

