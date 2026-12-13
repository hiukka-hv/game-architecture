# Templates and branches

`main` holds the core (`Assets/UnityArchitect`) and the application shell (`Assets/Game/Shell`): boot, splash, loading and
the Menu, which is the initial route. Game templates live on their own branches and add to it.

```
main                      core + application shell
├─ template/level-base    main + Assets/Game/LevelBase
└─ template/<genre>       main + Assets/Game/<Genre>
```

## Roles

| Layer | Holds | Does not hold |
| --- | --- | --- |
| Core (`main`) | Modules, the application shell (boot, splash, loading, Menu, popups, startup error), default screens that run with no game, and the extension points below. | Gameplay, game names, a game's art. |
| Template (`template/<genre>`) | What every game of one genre shares: its gameplay flow, modes, result popups and rewards, added through a feature set. It is also the working example of how a game plugs in. | A specific game's content, art or name. |
| Game (its own repository) | One game: rules, levels, art, audio, fonts, SDK configuration, and its own screens and flow, all under `Assets/Game/<Game>`. | Edits to core or template files, except where no extension point exists yet. |

A game changes the shell through extension points, not by editing shell files:

- **Screens and first route:** its feature set replaces the startup and navigation Loading scenes and the first
  route (see [What a template adds](#what-a-template-adds)). The replacement scene usually holds a Prefab Variant of
  the shell's screen, or a screen of its own when the behavior differs.
- **New popups and routes:** a UINavigation catalog and routes in its feature set.
- **Behavior:** services in its own installer, `IApplicationRouteContributor` for route content.

### What a game may edit

Every file has one role, told by its path, so the rule needs no list of names:

| Role | Path | A game |
| --- | --- | --- |
| Structure: code, flow, scenes, routes, prefabs, input maps and text of the core, shell and templates | everything not listed below | never edits it; it overrides through its feature set |
| Settings: values each game sets (SDK keys, defaults, catalogs) | `Assets/Game/Shell/Persistent/Configs/Services/**` except `Input` and `Localization`; a template's `Configs/Settings/**` | edits the values in place, so it keeps receiving new fields |
| Game content | `Assets/Game/<Game>/**` | owns it |
| Fixed by Unity or an SDK | `ProjectSettings/**`, `Assets/StreamingAssets/**`, `Assets/AddressableAssetsData/AddressableAssetSettings.asset` | edits it in place |

`Input` and `Localization` hold the shell's own action maps and text; a game adds its own through the feature set's
Input Actions and Localization fields.

When a game needs to change something no extension point covers, add the extension point on `main` and let it flow
down, rather than editing the shell in the game. Changes flow one way:

```
main ──merge──▶ template/<genre> ──patch──▶ game repository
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

`Tools/UnityArchitect.Templates/check_templates.py` also fails when a template adds files outside its own project
folder (`Assets/Game/<Template>`, any folder there but `Shell`) and new Addressables groups: that is core or shell work
and belongs on `main`.

A template's landing page is `.github/README.md`. GitHub shows it in place of the core's root `README.md`, so the
template describes itself without editing a file of `main`; `main` never adds that file. A game made from a template is
its own repository and rewrites the root `README.md` instead.

## What a template adds

Create `Assets/Game/<Genre>/` with a folder per scene it adds to or replaces, its own assembly, and one
`GameFeatureSet` per scene feature (*Create > Unity Architect > Application > Game Feature Set*) under
`<Genre>/<Scene>/Resources/GameFeatures/`.
The shell finds it at composition; no shell asset refers to it.

One project is active at a time. A feature set belongs to the project folder it lives in (`Assets/Game/<Project>/`);
one in a package belongs to a template. A project may hold several feature sets, for example one per game mode, but
feature sets from two project folders stop Play mode in the Editor and stop a build, with the projects named. Keep a
project you only borrow from outside `Assets`, or delete its `Resources/GameFeatures` folders.

`Resources/GameFeatures` is the **only** use of a `Resources` folder: the shell reads the feature sets synchronously
before Addressables starts. Everything else a template ships (prefabs, sprites, configs, level data) is registered in
its own Addressables group and loaded with `IResourceService` or `IUnityResourceService`, and released when its route
ends. Anything under `Resources` is packed into every build and indexed at startup whether or not it is used.

The shell, each template and each project list their Addressable assets, with a group each, in an
`AddressablesManifest` in their own `Editor` folder. A package cannot write the game's Addressables settings, so
*Tools > Unity Architect > Sync Addressables* registers every manifest's assets (address = file name), creates missing
groups and removes, from the groups the manifests name, entries none lists. It stops on two assets with the same file
name. A build and `AddressablesManifestTests` fail when the settings differ from the manifests. A project that
registered assets by hand runs *Create Addressables Manifests From Groups* once.

The shell's fonts and font profile live in the `ShellFonts` group and its Splash scene in `ShellSplash`. When a
feature set supplies a `LocalizedFontProfile` in Configs or a Splash Scene, Sync empties the matching group, so the
shell's fonts (about 40 MB with the CJK fonts) and Splash stay out of the game's build. Run Sync after adding either.
`ContentLoadingRulesTests` fails when a template breaks this rule.

| Field | What the shell does with it |
| --- | --- |
| Layer | `Template` for a template's feature sets, `Game` (the default) for a game's own. When both supply a config of the same type, or the same replacement (Play Route, Splash, Loading scenes, Initial Route), the game's wins. A feature set from a package must be `Template`; the Editor and the build check it. |
| Installers | Prefab whose `GameFeatureInstaller` components install with the shell's, ordered by `InstallAfter`. They run on the prefab asset, so they may only read serialized references. |
| Scenes | Added to the scene catalog. |
| Routes, Route Overrides | Added to application routing. |
| Play Route | Where the Menu's Play button goes. Without one the button is hidden. A game's replaces a template's (see Layer); two of one layer is an error. |
| Splash Scene | Replaces the shell's Splash scene (its title, logo and font), usually holding a Prefab Variant of the shell's splash screen. List it in Scenes too. A game's replaces a template's (see Layer); two of one layer is an error. |
| Startup Loading Scene | Replaces the shell's startup Loading scene. List it in Scenes too. A game's replaces a template's (see Layer); two of one layer is an error. |
| Navigation Loading Scene | Replaces the shell's loading scene between routes. List it in Scenes too. A game's replaces a template's (see Layer); two of one layer is an error. |
| Initial Route | Replaces the shell's first route (the Menu); a restart also returns there. List it in Routes too. A game's replaces a template's (see Layer); two of one layer is an error. |
| Configs | Settings configs used in place of the shell's of the same type: runtime mode and logging (`GameRuntimeConfig`), Debug, and every Persistent service config (Network, Save, Settings, Remote Config, Quality, Haptics, Local Notifications, Privacy, Analytics, Advertising, UI feedback, IAP, Player Account, Rewards, Tutorial), and the `LocalizedFontProfile` every localized text uses. A game's config replaces a template's of the same type (see Layer); two feature sets of one layer supplying the same type is an error. |
| Localization | Extra text. Mark each config **Extends Another Config**; repeating a key is an error. |
| Input Actions | Extra action maps, merged with the shell's. A repeated map name is an error. |
| Popup Catalogs | Popups opened in a scene the feature does not own (for example a game mode's result popups in the template's Gameplay scene): pick the scene's `GameScene` and the catalogs. They join that scene's UI Navigation catalogs, matched by the scene's address, which is its scene name. |

A replacement is a new scene in the feature's folder, usually holding a Prefab Variant of the shell's screen
(`StartupLoadingScreen`, `NavigationLoadingScreen`, `MenuScreen`) or a screen of its own. The shell's scenes stay
in the build but are never loaded while replaced.

A game keeps its configs in its own folder, so the folder moves between repositories with its settings.
A Persistent installer reads the replacement in `PrepareConfiguration`, which a scene scope calls with the parent
scope before installers validate. A template's `GameFeatureInstaller` does the same by overriding
`PrepareConfiguration(GameConfigOverrides)`, so a game can also replace the template's own configs; keep the
result in a non-serialized field, because feature installers run on the prefab asset.

When nothing is added, the shell uses its own assets unchanged. Persistent data registers through
`IPlayerProgressDefinitionContributor`, route content through `IApplicationRouteContributor`.

Template tests go in an Editor test assembly named `UnityArchitect.Game.Template.Tests`; the shell exposes its
internals and test fixtures to that name. Shell tests must not refer to a template: they use the samples under
`Assets/Game/Shell/Tests/Editor/Samples`.

## Create a template

```sh
git switch -c template/<genre> main
python -B Tools/UnityArchitect.Templates/new_template_feature.py <Genre> --apply
```

The [template tools](../Tools/UnityArchitect.Templates/README.md) also check that no template edits a file of `main`
and that `main` still merges into each one.

`template/level-base` is the working example: a feature set, its installer prefab, route, scene, input map,
localization, Addressables group and tests. Its `Assets/Game/LevelBase/Gameplay/README.md` explains the level flow, modes,
level catalogs and result popups that a level game builds on.

## Update a template

```sh
git switch template/<genre>
git merge main
```

Then run the Edit Mode tests. A conflict means rule 2 was broken somewhere; fix it on the branch that edited a shell
file instead of resolving it again at every merge.
