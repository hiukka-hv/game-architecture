# Templates and branches

Every game is built from three layers. Each layer is edited only in its own repository and reaches the next one as a
[bundle over git](../Tools/UnityArchitect.Packaging/README.md#bundles-over-git-what-games-install), released on the
`upm` branch. A package holds code only. Its scenes, prefabs, configs, fonts and sounds ship beside it as a Package
Manager sample, which the game imports and moves into its own folder once; from then on the game owns them.

```
main (game-architecture)              template/level-base
  Assets/UnityArchitect   modules ──merge──▶ = main
  Assets/Game/Shell       shell              + Assets/Game/LevelBase
        │ release                                   │ release
        ▼                                           ▼
  upm/core/<version>                         upm/levelbase/<version>
  com.unityarchitect.core                    com.unityarchitect.levelbase
    Shell/           code                      LevelBase/          code
    Samples~/Shell   content                   Samples~/LevelBase  content
                                               Samples~/<Example>  examples to copy
        │                                           │
        └──── git URL in Packages/manifest.json ────┴──▶ game repository
                                                          Game Setup > Create Game
                                                          ▼
                                                        Assets/Game/<Game>  (owns all content)
```

## Layers at a glance

```
CORE (main)               reusable parts every game uses; knows no genre or game
  Services                 Ads · Analytics · IAP · Save · Remote Config · Audio · Localization · Tutorial · Rewards
  Application flow         Boot → Splash → Loading → Menu → any route · screen and popup navigation
  Shared UI                Text · ActionButton · IconButton · Toggle · Slider · popup base · text styles
  Extension points         GameFeatureSet: Configs · Routes · Scenes · Popup Catalogs · Installers · font profile
  Tools                    Sync Addressables · automation bridge · validators
        │ used by
TEMPLATE (template/<genre>)
  Flow (required)          the genre's route and scene, its extension points (LevelMode), level flow, result,
                           pause, tutorial signals, campaign, rewards; a game uses it and never edits it
  Examples (to copy)       a sample mode, HUD, popups, configs and levels; a game copies what it wants into its
                           own folder and changes it freely
        │ followed by
GAME (own repository, Assets/Game/<Game>)
  The shell's and the template's content moved in from their samples (scenes, screens, popups, configs),
  its mode on the template's extension points, rules, levels, art, audio, fonts and its copies of the examples.
```

At run time the layers meet through the game's feature set and the template's extension points:

```
CORE (package code)              TEMPLATE (package code)               GAME (Assets/Game/<Game>)
GameFlowPipeline       ◀───── reads ───────────────────────────────── Shared/Configs/Flow (phases, steps)
GameFeatureContent     ◀── GameFeatures ───────────────────────────── the game's feature set (Layer Game):
  routing, scene catalog,                                               scenes, routes, overrides, configs,
  UI navigation, services                                               text, input maps, popup catalogs
                                 feature installers    ◀───────────── installers prefab of the feature set
                                 LevelSession, LevelMode ◀ inherits ── the game's mode and its config
shell UI code (Settings, Shop,   ◀─── prefabs use the code ────────── the game's screens and popups
  Pause, Tutorial, ...)
```

A fix or feature every game needs goes into the core or the template, never into a game as a patch: fix it there,
release, and raise the game's version.

## Folders

Folders go project, then scene, then function, then asset kind ([Naming](Naming.md#folder-layout)). `Shared` holds
what several scenes use.

A template's scene holds its flow, one folder per function, and keeps what a game copies in `Examples`:

```
Assets/Game/<Template>/
├─ Gameplay/                the template's scene
│  ├─ Scenes/  Configs/  Runtime/  Prefabs/   what the whole scene uses
│  ├─ GameFeatures/         the scene's feature set
│  ├─ <Function>/           the flow, required: Level (modes, level flow, campaign), Result, Pause, Tutorial, Debug
│  └─ Examples/<Example>/   to copy: a sample mode with its Hud, popups, configs, levels, feature set and Tests
├─ Shared/                  only when several of the template's scenes use it
├─ Editor/                  editors, validators, AddressablesManifest (flow assets only)
├─ Tests/Editor/<Function>/ tests of the flow; Tests/Support for what the examples' tests also use
├─ Tasks/                   task guides for a game made from the template
└─ CHANGELOG.md  Backlog.md
```

A template lists its examples in an `AddressablesManifest` of their own with **Examples** ticked. Sync registers it in
the template's repository, so the template still runs its sample mode, and skips it in a game that installs the
template as a package. An example's own feature set (a sample mode's installers, popups and text) has Layer
`Example`: it runs in the template's repository and is left out wherever a game's feature set is loaded. An example
runs on the template the way a game does: a config it supplies replaces the template's config of the same type (Game
over Example over Template). The template's package ships each example as a Package Manager sample (`Samples~`), not
as package content, so a game compiles none of it until it imports the sample (*Package Manager > the template >
Samples > Import*). A game takes an example by importing it and running
*Assets > Unity Architect > Copy Example To Game* on it (an imported sample's
`Assets/Samples/<Package>/<Version>/<Sample>/…` goes to `Assets/Game/<Game>/<Sample>/…`): the copy lands in the same
scene folder of `Assets/Game/<Game>`, named after the game, with a new GUID, and the game changes it freely. A build stops while a game's feature set still
uses an example from the package.

The shell's and the template's own content (their scenes, screens, popups and configs, not the examples) ship
as one content sample each (`Shell`, `<Template>`). A new game gets it, and the example it starts from, with
*Game Setup > Create Game*: unlike *Copy Example To Game*, this keeps every GUID and file name, because file names are
Addressables addresses that configs name. A file the game already has is left alone and listed.

A game follows the same split, with one folder per function inside each scene:

```
Assets/Game/<Game>/
├─ Shared/                  Fonts (font, outline materials, text styles), Art, Audio, Prefabs,
│                           Configs (replacement service configs, font profile), Localization
├─ Menu/                    Scenes, Configs, Screen, Settings
├─ Gameplay/                Configs, then one folder per function: Board, Levels, Boosters, Hud, Tutorial,
│                           Result, Pause (each with Runtime, Prefabs, Art, Configs as needed)
├─ Editor/                  the game's tools and AddressablesManifest
├─ Tests/Editor/
├─ GameFeatures/            the game's feature set
└─ Documentation/           README and Changelog
```

## Roles

| Layer | Holds | Does not hold |
| --- | --- | --- |
| Core (`main`) | What every game uses: modules and the application shell (boot, splash, loading, Menu, popups, startup error), default screens that run with no game, and the extension points below. | Gameplay, game names, a game's art. |
| Template (`template/<genre>`) | The flow every game of one genre shares: its gameplay scene and route, modes, result popups and rewards, added through a feature set. It is also the working example of how a game plugs in. | A specific game's content, art or name. |
| Game (its own repository) | One game: the shell's and the template's content moved in from their samples, which it now owns and edits, and its own rules, levels, art, audio, fonts, SDK configuration, screens and flow, all under `Assets/Game/<Game>`. | Edits of core or template code. |

A game extends the template through its own feature set (Layer `Game`):

- **Add** what the template does not have: a game mode, popups, HUD, services, routes, text, input maps.
- **Change** what came in from the samples: edit the moved config, screen or popup in place, or make its own and
  point the feature set, a route or a catalog at it, then delete the moved one it no longer uses. The template's
  feature set arrives with its sample (Layer `Template`); a game may keep it or fold its fields into its own and
  delete it, so one feature set describes the whole game.

The template's code stays unchanged for every other game.

See [What a template adds](#what-a-template-adds) for every field.

### What a game may change

A game installs the shell and its template as packages. Unity keeps an installed package read-only, so a game
cannot edit the core's or the template's code; their content is the game's once moved in:

| Role | Path | A game |
| --- | --- | --- |
| Core and template code and editor tools | `Packages/com.unityarchitect.*` | never edits it; it extends it through its feature set and the template's extension points |
| Content moved in from the samples, and the game's own | `Assets/Game/<Game>/**` | owns it and edits it |
| Fixed by Unity or an SDK | `Packages/manifest.json`, `ProjectSettings/**`, `Assets/StreamingAssets/**`, `Assets/AddressableAssetsData/**` | edits it in place |

A content change made in the core or the template (a new popup, a reworked screen) reaches a game only when the game
imports the sample again and moves it in: new files arrive, files the game already has stay as the game left them,
and the game compares and takes what it wants by hand.

When a game needs something no extension point covers, or finds a bug in the core or the template, fix it in that
layer's repository, publish it and update the game's version (see [A game](#a-game)). Changes flow one way:

```
main ──merge──▶ template/<genre> ──publish──▶ game repository
```

## Rules

These rules are for the core and template branches; a game never edits their files.

- **J1** Change the core, a module or the startup flow on `main` only, then merge `main` into every template branch.
- **J2** A template branch **adds** files. It does not edit a file that exists on `main`; Unity scenes, prefabs and
  assets cannot be merged reliably. If something has to change in the shell, add an extension point on `main`. Two
  exceptions: `Assets/AddressableAssetsData/AddressableAssetSettings.asset`, where a template that adds an
  Addressables group adds its entry, and the baselines `source-rules-baseline.json` and `unity-files-baseline.json`
  in `Tools/UnityArchitect.Validation`, which every branch keeps for itself. When a merge of `main` conflicts on a
  baseline, keep the template's file and run the check again with `--update-baseline`.
- **J3** Never merge a template branch back into `main`.
- **J4** A template keeps its scenes and content in its own Addressables group, not in the shell's `Scenes` group,
  which the scene authoring wizard proposes by default.
- **J5** A template adds files only inside its own project folder (`Assets/Game/<Template>`, any folder there but
  `Shell`), its own Addressables groups (`Assets/AddressableAssetsData/AssetGroups`), its `.github/README.md` and its
  package definition in `Tools/UnityArchitect.Packaging`: `bundles/<name>.json`, `packages/<name>.json` and
  `templates/<name>-{bundle,package}-{README,CHANGELOG}.md`, where `<name>` is the project folder in lower case.
  A file anywhere else is core or shell work and belongs on `main`; `Tools/UnityArchitect.Templates/check_templates.py`
  fails on it.
- **J6** A template's flow offers its moments as contracts a game's part registers for: the route opening and closing,
  the level prepared, begun, ended and released, and each place where parts take turns as a list of steps ordered by
  data (H8, H9). A game adds a HUD part, a banner or a check before the loss by registering it, never by editing the
  flow or by growing one class that knows every part. A template's example follows Features, Prefabs and Unity Scripts
  in full, because a game copies it.

A template's landing page is `.github/README.md`. GitHub shows it in place of the core's root `README.md`, so the
template describes itself without editing a file of `main`; `main` never adds that file. A game made from a template is
its own repository and rewrites the root `README.md` instead.

A template's changes and open work go in `Assets/Game/<Template>/CHANGELOG.md` and `Assets/Game/<Template>/Backlog.md`.
The root `CHANGELOG.md` and `Documentation/Backlog.md` belong to `main` (J2), so a merge of `main` never conflicts on
them.

## What a template adds

Create `Assets/Game/<Genre>/` with a folder per scene it adds to or replaces, its own assembly, and one
`GameFeatureSet` per scene feature (*Create > Unity Architect > Application > Game Feature Set*) under
`<Genre>/<Scene>/GameFeatures/`, then run *Tools > Unity Architect > Sync Addressables*.
The shell finds it at composition; no shell asset refers to it.

One project is active at a time. A feature set belongs to the project folder it lives in (`Assets/Game/<Project>/`);
one in a package belongs to a template. A project may hold several feature sets, for example one per game mode, but
feature sets from two project folders stop Play mode in the Editor and stop a build, with the projects named. Keep a
project you only borrow from outside `Assets`, or delete its `GameFeatures` folders.

Feature sets ship in Addressables with the label `game-feature-set`. Sync Addressables registers and labels them: one
already in a group stays there, a new one goes to the group `GameFeatures`. Put it in the group that holds most of the
game's content, so configs its installers and the game's popups share are packed once. The Editor reads feature sets
straight from the project; a build loads them while the application starts, and stops when one is not registered.

A bundle holds its own copy of an asset the built-in Bootstrap scene also references, so compare routes, scenes and
packs by id, never by reference.

`Resources/GameFeatures` still works for a project made before this. To move one: move the folder out of `Resources`
in Unity (keep the `.meta` files), then Sync Addressables. WebGL cannot wait for bundles at startup, so a WebGL game
keeps the feature sets in `Resources/GameFeatures`. Never use a `Resources` folder for anything else. Everything else
a template ships (prefabs, sprites, configs, level data) is registered in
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
| Configs | Settings configs used in place of the shell's of the same type: runtime mode and logging (`GameRuntimeConfig`), Debug, startup (`SplashConfig`, `LoadingConfig`, `TransitionConfig` with the overlay color), and every Persistent service config (Network, Save, Settings, Remote Config, Quality, Haptics, Local Notifications, Privacy, Analytics, Advertising, UI feedback, IAP, Player Account, Rewards, Tutorial), and the `LocalizedFontProfile` every localized text uses. A game's config replaces a template's of the same type (see Layer); two configs of one layer that fit the same setting are an error, also sibling types such as a Firebase provider and a composite analytics provider: list only the one to use. |
| Localization | Extra text. Mark each config **Extends Another Config**; repeating a key is an error. |
| Input Actions | Extra action maps, merged with the shell's. A repeated map name is an error. |
| Popup Catalogs | Popups opened in a scene the feature does not own (for example a game mode's result popups in the template's Gameplay scene): pick the scene's `GameScene` and the catalogs. They join that scene's UI Navigation catalogs, matched by the scene's address, which is its scene name. |

In a template's or the shell's repository a replacement is a new scene in the feature's folder holding a screen of
its own. In a game, the shell's screens (`StartupLoadingScreen`, `NavigationLoadingScreen`, `MenuScreen`) are already
the game's after the move: edit them, or make new ones and delete what nothing loads any more.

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

## A game

This is the one way to start a game; the other documents point here. Set the game up once:

1. In Unity Hub create a project with the version in `ProjectSettings/ProjectVersion.txt` from an empty template
   without URP: *Create Game* assigns the game's own pipeline asset only when the project has none. Close the project.
2. Merge the registries and dependencies below into its `Packages/manifest.json`, keeping the lines Unity wrote. Unity
   does not follow git dependencies, so every bundle, UniTask and each SDK is listed. The bundle lines with their
   current versions come from
   `python -B Tools/UnityArchitect.Packaging/bundle_packages.py manifest core levelbase adjust applovin-max firebase`,
   run in the template's checkout; a game without a template leaves `levelbase` out.

   ```json
   {
     "scopedRegistries": [
       {
         "name": "AppLovin MAX Unity",
         "url": "https://unity.packages.applovin.com/",
         "scopes": [
           "com.applovin.mediation.ads",
           "com.applovin.mediation.adapters",
           "com.applovin.mediation.dsp"
         ]
       },
       {
         "name": "UnityArchitect Firebase Registry",
         "url": "https://hiukka-hv.github.io/unityarchitect-sdk-catalog",
         "scopes": [
           "com.google.firebase",
           "com.google.external-dependency-manager"
         ]
       }
     ],
     "dependencies": {
       "com.adjust.sdk": "https://github.com/adjust/unity_sdk.git?path=Assets/Adjust#v5.8.0",
       "com.applovin.mediation.ads": "8.7.1",
       "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11",
       "com.google.firebase.analytics": "13.15.0",
       "com.google.firebase.app": "13.15.0",
       "com.google.firebase.remote-config": "13.15.0",
       "com.unity.render-pipelines.universal": "17.3.0"
     }
   }
   ```

3. Open the project and wait until it compiled and the core imported *TMP Essential Resources*. Unity may restart once.
4. Open *Tools > Unity Architect > Game Setup*, type the game's name, choose *Sample Game* or *Empty game* and press
   *Create Game*. The scenes, screens, popups and configs land in `Assets/Game/<Game>/`, the example in
   `Gameplay/<Example>`, and the game's feature set, Build Settings, render pipeline and Addressables are set
   ([Game Setup](../Assets/Game/Shell/README.md#game-setup)).
5. Play the Bootstrap scene through to the Menu. Firebase logs errors until step 6; the game runs on its defaults.
6. Supply what belongs to this game only: `Assets/google-services.json` and `Assets/GoogleService-Info.plist` from its
   own Firebase project, the Adjust app tokens in its `AdjustConfig`, the AppLovin MAX SDK key and ad unit ids, and the
   bundle id, company and product name ([Project settings and builds](Tasks/SettingsAndBuild.md)).
7. Give the game's own code its own assemblies. The template's feature set (Layer `Template`) can stay, or its fields
   can move into the game's (see [Roles](#roles)).

Then build the game in its own folder:

| To | Do |
| --- | --- |
| Add a mode, popup, HUD or service | Put the assets and code in `Assets/Game/<Game>`; register them through the template's extension points (for a level game, its mode catalog) and the feature set's Installers, Popup Catalogs, Localization and Input Actions. |
| Change a setting of the shell or the template | Edit the moved config in `Assets/Game/<Game>`; it is listed in the feature set's Configs already. Keep its file name: names are Addressables addresses, and the project folder already says whose it is. |
| Change a screen or popup | Edit the moved prefab or scene. A different one of the game's own goes in the scene's folder; point the route, catalog or feature set field at it and delete the moved one. |

To take a fix or a feature from the core or the template, raise the bundle tag in `Packages/manifest.json` and run
Sync Addressables and the game's tests. Code changes need nothing more; for content changes see
[What a game may change](#what-a-game-may-change).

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

Then run the Edit Mode tests. A conflict outside a baseline (J2) means J2 was broken somewhere; fix it on the branch
that edited a shell file instead of resolving it again at every merge.

To release it to games, run `align_dependencies.py --apply` (it moves the template to the next beta when the core's
versions changed), then release the template bundle on the `upm` branch as
[Bundles over git](../Tools/UnityArchitect.Packaging/README.md#bundles-over-git-what-games-install) describes.
