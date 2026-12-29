# Game Layer Agent Guide

These rules apply to all project-owned content under `Assets/Game`. The repository root `AGENTS.md` still applies.
Where folders, assets and configs go is in [Naming](../../Documentation/Naming.md) (D12–D28, D36–D38); how a feature is
split into parts is in [Features](../../Documentation/Features.md), how its prefabs are split, reused and configured in
[Prefabs](../../Documentation/Prefabs.md), and how its scripts use Unity in
[Unity Scripts](../../Documentation/UnityScripts.md). On a template branch, also read the template's landing
page `.github/README.md` and its task guides in `Assets/Game/<Template>/Tasks/`. A game built from a template reads
those guides in the template's installed package (`Packages/com.unityarchitect.<template>/`, folder `Tasks`) or in the
template's repository checked out next to it.

## Ownership

- **C1** Treat `Assets/UnityArchitect` as the reusable architecture product.
- **C2** Treat `Assets/Game` as the projects' composition, configuration, presentation and content layer, one folder
  per project ([Naming](../../Documentation/Naming.md#folder-layout), D13).

## Composition

- **C3** Keep exactly one project composition root, `GameApplicationCompositionRoot`, in the Bootstrap hierarchy. It is
  the only Game component that derives from `UnityApplicationInstaller`, and it selects genre defaults, providers,
  project modules, replacements and extensions before the application is built.
- **C4** Treat `GameFeatureInstaller` components as contributions the root owns. Declare their order with
  `InstallAfter` ([Architecture](../../Documentation/Architecture.md), I4).
- **C5** Keep application scenes project-owned and thin. Reusable lifecycle and flow behavior belongs in the owning
  Foundation, module or genre package.
- **C6** Put mechanics, level rules, win and loss conditions, progression, rewards and other product policy in the
  owning feature. A genre may depend only on their narrow contracts and outcomes.

## Resources and authoring

- **C7** Never put content in a `Resources` folder and never call `Resources.Load`. Load prefabs, sprites, configs and
  data through `IResourceService` or `IUnityResourceService` registered in the owner's Addressables manifest
  ([which group](../../Documentation/Tasks/Addressables.md)).
  `GameFeatureSet` assets go in a `GameFeatures` folder, which Sync Addressables registers.
- **C8** Author UI and prefabs in the Editor. Feature code may instantiate a prefab, bind data and toggle states, but
  never builds a hierarchy (`new GameObject`, `AddComponent`) or saves a prefab it built. Configuration and game
  data are ScriptableObject assets, not JSON.

## Extending a template

- **C9** Treat Foundation, reusable module and genre package source as read-only while implementing a game; put
  product changes under `Assets/Game`. Branch rules are in [Templates](../../Documentation/Templates.md#rules)
  (J1–J6).
- **C10** Customize a template through explicit `Configure`, `Replace`, ordered `Add` or `Decorate` contracts. Do not
  bypass the owning application or genre flow.
- **C11** Put a replacement implementation under its real owner, such as `<Game>/Loading/Runtime` or
  `<Game>/Gameplay/PlayAttempts/Runtime`.
- **C12** Use project-owned config assets for data changes and Prefab Variants or project-owned presenters and views
  for visual changes. Never edit a package config or prefab in place.
- **C13** When a required extension point is absent, first implement a game-owned adapter or feature. Change a genre
  contract only when the extension is reusable, preserves defaults and has package-level validation.

## Assemblies

- **C14** Runtime Game code compiles into `UnityArchitect.Game`, Editor code into `UnityArchitect.Game.Editor`, tests
  into the applicable Game test assembly.
- **C15** Never let project code fall back to `Assembly-CSharp` or `Assembly-CSharp-Editor`.
- **C16** A feature outside the current assembly directory joins the owning assembly through an Assembly Definition
  Reference, or receives a new assembly only when a real dependency, packaging, platform or test boundary
  justifies it.
- **C17** Do not create an assembly merely because a feature folder exists.

## World objects and effects

- **C19** World objects draw in sorting layers named by role, back to front (for example `Background`, `Board`,
  `Items`, `Effects`); `sortingOrder` orders objects inside one layer, and code changes only that order, never the
  layer to fix an overlap. Parts that draw as one (a piece, its shadow, its contents) sit under one `SortingGroup`.
- **C20** An effect shown over UI is a UI particle inside that canvas; a world particle never draws over a Screen
  Space Overlay canvas. A world effect's renderer is in the `Effects` layer.
- **C21** Objects a level makes and removes often (pieces, effects, list rows) come from a pool: an Addressable prefab
  through `IUnityGameObjectPoolService`, a prefab in a serialized field through `IObjectPool<GameObject>`
  ([Pooling](../UnityArchitect/Modules/Pooling/README.md)); never a pool of the game's own.

## Unity identity

- **C18** Give every newly created Unity asset and folder a unique `.meta` GUID. Moving, renaming and reorganizing
  follow [Naming › Renaming](../../Documentation/Naming.md#renaming) (D33–D35).
