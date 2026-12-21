# Game Layer Agent Guide

## Scope

These rules apply to all project-owned content under `Assets/Game`.
The repository root `AGENTS.md` still applies; this file owns the closer Game
layer conventions.

## Ownership Model

- Treat `Assets/UnityArchitect` as the reusable architecture product.
- Treat `Assets/Game` as the projects' composition, configuration,
  presentation, and content layer. Each project owns one folder: `Shell` for
  the application shell on `main`, a template's or game's own name otherwise.
  Never add a file to another project's folder.
- Inside a project folder, go scene, then function, then asset kind, as
  [Naming](../../Documentation/Naming.md#folder-layout) describes. The shell's
  scenes are `Bootstrap`, `Splash`, `Persistent`, `Loading` and `Menu`; what
  several of them use lives in `Shared`.
- Keep thin project feature installers under `Shell/Bootstrap/Runtime/Installers`.
  Keep bootstrap lifecycle owners and failure handling directly under
  `Shell/Bootstrap/Runtime`.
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
- Group persistent project adapters under `Shell/Persistent/Runtime/<Module>`.
  Mobile-only adapters belong under `Shell/Persistent/Runtime/Mobile/<Module>` while
  the shared mobile assembly definition remains at the `Mobile` boundary.
- Mirror the runtime responsibility below the owning test mode, such as
  `Tests/Editor/Bootstrap`. Do not mirror folders that have no tests.
- Keep an asset used by only one function inside that function's folder,
  including its scripts, configs, prefabs, art, audio and scenes.
- Promote content to the project's `Shared` folder only after several scenes
  require it.
- Do not create catch-all `Common`, `Misc`, `Managers`, or `Helpers` folders.
- Do not create empty placeholder folders. Add a focused subfolder only when
  its owner has matching content.

## Configuration Layout

- Keep a config in the `Configs` folder of the scene or function that uses it:
  a scene's `GameScene` and presentation tuning next to that scene, shared ones
  (`GameRuntimeConfig`, the scene catalog, transition, application flow under
  `Configs/Flow` with `Conditions`, `Scopes` and `Steps`) in `Shell/Shared/Configs`.
- Keep project-level service configuration under
  `Shell/Persistent/Configs/Services/<Module>`, even when a module currently owns
  one asset. A game edits these values in place, so the paths are part of the
  adoption contract.
- Keep Editor-only configuration under the owning `Editor` folder, never in a
  runtime configuration location.
- Feature-owned configuration belongs to that feature's `Configs` in its own
  project folder, not the application-wide service configuration tree.

## Genre Template Consumption

- Never put content in a `Resources` folder and never call `Resources.Load`. Load prefabs, sprites, configs and data
  through `IResourceService` or `IUnityResourceService` from an Addressables group owned by the feature. `GameFeatureSet`
  assets go in a `GameFeatures` folder, which Sync Addressables registers.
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
  `<Game>/Loading/Runtime` or `<Game>/Gameplay/PlayAttempts/Runtime`. Do not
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

Folder, asset and identifier names follow [Naming](../../Documentation/Naming.md),
which applies to the whole repository.

## Unity Identity and Migration

- Move or rename every Unity asset together with its `.meta` file so its GUID
  remains stable.
- Give every newly created Unity asset and folder a unique `.meta` GUID.
- Treat folder or naming reorganization as a dedicated exact change list; do
  not combine it incidentally with feature behavior changes.
- After an approved filesystem batch, refresh Unity once, then verify import,
  compiler diagnostics, focused tests, meta pairs, global GUID uniqueness,
  stale paths, architecture manifest freshness, and marker cleanup.

