# Templates and branches

`main` holds the core (`Assets/UnityArchitect`) and the application shell (`Assets/Game`): boot, splash, loading and
the Menu, which is the initial route. Game templates live on their own branches and add to it.

```
main                      core + application shell
├─ template/level-base    main + Assets/Game/Features/Gameplay
└─ template/<genre>       main + that genre's feature folder
```

## Rules

1. Change the core, a module or the startup flow on `main` only, then merge `main` into every template branch.
2. A template branch **adds** files. It does not edit a file that exists on `main`; Unity scenes, prefabs and assets
   cannot be merged reliably. If something has to change in the shell, add an extension point on `main`.
3. Never merge a template branch back into `main`.

A template keeps its scenes and content in its own Addressables group, not in the shell's `Scenes` group, which
the scene authoring wizard proposes by default.

The one exception to rule 2 is `Assets/AddressableAssetsData/AddressableAssetSettings.asset`: a template that adds an
Addressables group adds its entry there.

`Tools/UnityArchitect.Templates/check_templates.py` also fails when a template adds files outside its own folder
(`Assets/Game/Features` and new Addressables groups): that is core or shell work and belongs on `main`.

A template's landing page is `.github/README.md`. GitHub shows it in place of the core's root `README.md`, so the
template describes itself without editing a file of `main`; `main` never adds that file. A game made from a template is
its own repository and rewrites the root `README.md` instead.

## What a template adds

Create `Assets/Game/Features/<Genre>/` with its own assembly, and one `GameFeatureSet`
(*Create > Unity Architect > Application > Game Feature Set*) under `Features/<Genre>/Resources/GameFeatures/`.
The shell finds it at composition; no shell asset refers to it.

`Resources/GameFeatures` is the **only** use of a `Resources` folder: the shell reads the feature sets synchronously
before Addressables starts. Everything else a template ships (prefabs, sprites, configs, level data) is registered in
its own Addressables group and loaded with `IResourceService` or `IUnityResourceService`, and released when its route
ends. Anything under `Resources` is packed into every build and indexed at startup whether or not it is used.
`ContentLoadingRulesTests` fails when a template breaks this rule.

| Field | What the shell does with it |
| --- | --- |
| Installers | Prefab whose `GameFeatureInstaller` components install with the shell's, ordered by `InstallAfter`. They run on the prefab asset, so they may only read serialized references. |
| Scenes | Added to the scene catalog. |
| Routes, Route Overrides | Added to application routing. |
| Play Route | Where the Menu's Play button goes. Without one the button is hidden. Only one feature set may supply it. |
| Startup Loading Scene | Replaces the shell's startup Loading scene. List it in Scenes too. Only one feature set may supply it. |
| Navigation Loading Scene | Replaces the shell's loading scene between routes. List it in Scenes too. Only one feature set may supply it. |
| Initial Route | Replaces the shell's first route (the Menu); a restart also returns there. List it in Routes too. Only one feature set may supply it. |
| Localization | Extra text. Mark each config **Extends Another Config**; repeating a key is an error. |
| Input Actions | Extra action maps, merged with the shell's. A repeated map name is an error. |

A replacement is a new scene in the feature's folder, usually holding a Prefab Variant of the shell's screen
(`StartupLoadingScreen`, `NavigationLoadingScreen`, `MenuScreen`) or a screen of its own. The shell's scenes stay
in the build but are never loaded while replaced.

When nothing is added, the shell uses its own assets unchanged. Persistent data registers through
`IPlayerProgressDefinitionContributor`, route content through `IApplicationRouteContributor`.

Template tests go in an Editor test assembly named `UnityArchitect.Game.Template.Tests`; the shell exposes its
internals and test fixtures to that name. Shell tests must not refer to a template: they use the samples under
`Assets/Game/Tests/Editor/Samples`.

## Create a template

```sh
git switch -c template/<genre> main
python -B Tools/UnityArchitect.Templates/new_template_feature.py <Genre> --apply
```

The [template tools](../Tools/UnityArchitect.Templates/README.md) also check that no template edits a file of `main`
and that `main` still merges into each one.

`template/level-base` is the working example: a feature set, its installer prefab, route, scene, input map,
localization, Addressables group and tests. Its `Assets/Game/Features/Gameplay/README.md` explains the level flow, modes,
level catalogs and result popups that a level game builds on.

## Update a template

```sh
git switch template/<genre>
git merge main
```

Then run the Edit Mode tests. A conflict means rule 2 was broken somewhere; fix it on the branch that edited a shell
file instead of resolving it again at every merge.
