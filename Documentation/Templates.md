# Templates and branches

Every game is built from three layers. Each layer is edited only in its own repository and reaches the next one as a
[bundle over git](../Tools/UnityArchitect.Packaging/README.md#bundles-over-git-what-games-install), released on the
`upm` branch:

```
main                      core + application shell     ──release──▶ com.unityarchitect.core
└─ template/level-base    main + Assets/Game/LevelBase ──release──▶ com.unityarchitect.levelbase
                                                          ──install──▶ game repository (Assets/Game/<Game>)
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
  Its mode on the template's extension points, rules, levels, art, audio, fonts, its copies of the examples
  and the configs that replace the core's or the template's.
```

A fix or feature every game needs goes into the core or the template, never into a game as a patch: fix it there,
release, and raise the game's version.

## Folders

Folders go project, then scene, then function, then asset kind ([Naming](Naming.md#folder-layout)). `Shared` holds
what several scenes use.

A template keeps its flow and its examples apart inside each scene:

```
Assets/Game/<Template>/
├─ Shared/                  configs and art the template's scenes share
├─ Gameplay/
│  ├─ Flow/                 required: modes, level flow, result, pause, tutorial signals, campaign
│  ├─ Scenes/  Configs/
│  └─ Examples/             to copy: sample mode, Hud, Win/Lose/Pause popups, sample configs and levels
├─ Editor/                  editors, validators, AddressablesManifest (flow assets only)
├─ Tests/
└─ Resources/GameFeatures/
```

A template lists its examples in an `AddressablesManifest` of their own with **Examples** ticked. Sync registers it in
the template's repository, so the template still runs its sample mode, and skips it in a game that installs the
template as a package. An example's own feature set (a sample mode's installers, popups and text) has Layer
`Example`: it runs in the template's repository and is left out wherever a game's feature set is loaded. An example
runs on the template the way a game does: a config it supplies replaces the template's config of the same type (Game
over Example over Template). The template's package ships each example as a Package Manager sample (`Samples~`), not
as package content, so a game compiles none of it until it imports the sample (*Package Manager > the template >
Samples > Import*). A game takes an example by importing it and running
*Assets > Unity Architect > Copy Example To Game* on it (an imported sample's `Assets/Samples/<Package>/<Version>/<Sample>/…` goes to `Assets/Game/<Game>/<Sample>/…`): the copy lands in the same scene folder of `Assets/Game/<Game>`,
named after the game, with a new GUID, and the game changes it freely. A build stops while a game's feature set still
uses an example from the package.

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
├─ Resources/GameFeatures/  the game's feature set
└─ Documentation/           README and Changelog
```

## Roles

| Layer | Holds | Does not hold |
| --- | --- | --- |
| Core (`main`) | What every game uses: modules and the application shell (boot, splash, loading, Menu, popups, startup error), default screens that run with no game, and the extension points below. | Gameplay, game names, a game's art. |
| Template (`template/<genre>`) | The flow every game of one genre shares: its gameplay scene and route, modes, result popups and rewards, added through a feature set. It is also the working example of how a game plugs in. | A specific game's content, art or name. |
| Game (its own repository) | One game: it runs the template's flow and extends it with its own rules, levels, art, audio, fonts, SDK configuration, screens and flow, all under `Assets/Game/<Game>`. | Copies or edits of core or template files. |

A game extends the template in two ways, both through its own feature set (Layer `Game`):

- **Add** what the template does not have: a game mode, popups, HUD, services, routes, text, input maps.
- **Replace** what the template or the shell has with its own: a config of the same type (ad, analytics, tutorial,
  font, gameplay settings) or a whole screen (Play Route, Initial Route, Splash and Loading scenes). The game's wins
  over the template's, so the template stays unchanged for every other game.

See [What a template adds](#what-a-template-adds) for every field.

### What a game may change

A game installs the shell and its template as packages. Unity keeps an installed package read-only, so a game
cannot edit, or open, a file or scene of the core or the template; the rule needs no list of names:

| Role | Path | A game |
| --- | --- | --- |
| Core and template: code, flow, scenes, routes, prefabs, configs, input maps and text | `Packages/com.unityarchitect.*` | never edits it; it adds or replaces through its feature set |
| Game content and its replacement configs | `Assets/Game/<Game>/**` | owns it |
| Fixed by Unity or an SDK | `Packages/manifest.json`, `ProjectSettings/**`, `Assets/StreamingAssets/**`, `Assets/AddressableAssetsData/**` | edits it in place |

A game's own scenes, prefabs and configs open and save as usual. To see a template's screen, play the game: the
template's scenes open only in the template's own repository. Changing a template's screen for one game means
replacing it (see above), never copying the template into the game.

When a game needs something no extension point covers, or finds a bug in the core or the template, fix it in that
layer's repository, publish it and update the game's version (see [A game](#a-game)). Changes flow one way:

```
main ──merge──▶ template/<genre> ──publish──▶ game repository
```

## Rules

These rules are for the core and template branches; a game never edits their files.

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
| Configs | Settings configs used in place of the shell's of the same type: runtime mode and logging (`GameRuntimeConfig`), Debug, startup (`SplashConfig`, `LoadingConfig`, `TransitionConfig` with the overlay color), and every Persistent service config (Network, Save, Settings, Remote Config, Quality, Haptics, Local Notifications, Privacy, Analytics, Advertising, UI feedback, IAP, Player Account, Rewards, Tutorial), and the `LocalizedFontProfile` every localized text uses. A game's config replaces a template's of the same type (see Layer); two feature sets of one layer supplying the same type is an error. |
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

## A game

Set the game up once:

1. Add the core and template bundles to `Packages/manifest.json` as git URLs, for example
   `https://github.com/hiukka-hv/game-architecture.git?path=/com.unityarchitect.levelbase#upm/levelbase/<version>`.
   `bundle_packages.py manifest` prints the lines; see
   [Bundles over git](../Tools/UnityArchitect.Packaging/README.md#bundles-over-git-what-games-install). Unity does not
   follow git dependencies, so list the core next to the template.
2. Import *TMP Essential Resources*.
3. Create `Assets/Game/<Game>/` with its own assemblies and one `GameFeatureSet` under `Resources/GameFeatures`. Leave
   its Layer at `Game`.
4. Run *Tools > Unity Architect > Sync Addressables* and put the shell's Bootstrap scene first in Build Settings.

Then build the game in its own folder:

| To | Do |
| --- | --- |
| Add a mode, popup, HUD or service | Put the assets and code in `Assets/Game/<Game>`; register them through the template's extension points (for a level game, its mode catalog) and the feature set's Installers, Popup Catalogs, Localization and Input Actions. |
| Change a setting of the shell or the template | Copy that config into `Assets/Game/<Game>/Configs`, give it a name of the game's own and add it to the feature set's Configs. |
| Replace a screen | Make the game's scene (a copy of the template's is a fine start) and route in its folder, list them in Scenes and Routes, and point Play Route, Initial Route or the Splash and Loading fields at them. |

To take a fix or a feature from the core or the template, raise the bundle tag in `Packages/manifest.json` and run
Sync Addressables and the game's tests. A game's folder never changes for it.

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

To release it to games, run `align_dependencies.py --apply` (it moves the template to the next beta when the core's
versions changed), then release the template bundle on the `upm` branch as
[Bundles over git](../Tools/UnityArchitect.Packaging/README.md#bundles-over-git-what-games-install) describes.
