# Grouping Addressable assets

## When

A new asset loaded by address, a new level pack, or a build whose bundles repeat assets or put everything together.

## What already exists

- Registration by owner: `AddressablesManifest` and `AddressablesSync`
  ([Addressables Sync](../../Assets/Game/Shell/Editor/Addressables/README.md)); `addressables.register` from a tool.
- A build that stops when the groups differ from the manifests (`AddressablesManifestBuildValidator`).
- Loading and releasing: [Resource](../../Assets/UnityArchitect/Modules/Resource/README.md).

## Where

A group is a bundle: what is loaded and unloaded together shares one. Code loads by address or GUID, never by group
name, so moving an entry to another group changes no reference.

| Group | Holds | Listed in a manifest |
| --- | --- | --- |
| `Resident` | Small assets used from start to end: button sounds, the text shader | yes |
| `ShellSplash` | The Splash scene | yes, the shell's |
| `Scenes` | Scenes, one bundle each (Bundle Mode *Pack Separately*) | yes |
| `GameFeatures` | Feature sets | no, Sync registers them under their label |
| `Menu`, `Gameplay` | What code loads by address in that scene: popups, HUD, mode configs, sounds, music | yes |
| `Levels` | A game's level prefabs; one group per pack when there are many (`Levels_Pack01`) | no, the level tools register them |
| `ShellFonts` | The shell's fonts and font profile; Sync empties it once a game's feature set has its own profile | yes, the shell's |
| `Fonts` | A game's own fonts, their source files, materials and font profile | no |
| `Shared` | What several bundles use and nobody loads by address: atlases, sprites, materials, configs | no |

## Steps

1. Loaded by address: add it to its owner's manifest with the group of the scene that loads it, then sync. The
   address is the file name (D10).
2. Only used by other assets: do not register it while one bundle uses it; that bundle carries it.
3. Used by two bundles or more: register it in `Shared`, or in `Fonts`, with the label `manual-address`, which keeps
   the project path Unity gives it as its address. Without the label the
   [file-name rule](../../Assets/UnityArchitect/Modules/Resource/README.md#addresses-are-file-names) renames it, and an
   image can then take the address of a sound. Unregistered, every bundle carries a copy: the build grows, and a config
   or sprite becomes two objects that compare as different.
4. A sprite in an atlas: register the atlas in the same group too. An atlas that is not registered is copied into
   each bundle whose prefabs use its sprites.
5. Fonts first: a font asset with a dynamic fallback brings its source file, several megabytes per language, into
   every bundle with a text.
6. Find repeats with *Window > Asset Management > Addressables > Analyze > Check Duplicate Bundle Dependencies*. Read
   the result and place each asset by steps 3 to 5; do not press **Fix**. It puts everything in one group named
   `Duplicate Asset Isolation`, which mixes scenes and has to be made again after each change. When a project has
   that group, move its entries to `Fonts` and `Shared`, then delete it; deleting it first brings the repeats back.
7. When moving entries between groups, keep each entry's GUID, address and labels, and compare them before and after.
   List the entry in a manifest before moving it to a group a manifest names: Sync removes what no manifest lists.
   For the same reason no manifest names `Shared`, `Fonts` or a game's `Levels`; a template's example keeps its few
   levels in `Gameplay`, in its manifest, because a package registers its content that way.
8. Build the Addressables content for the target platform and read the build report
   (*Window > Asset Management > Addressables > Addressables Report*): bundle sizes and duplicated assets.

## Rules

A3, B5, C7, D10, D36.

## Check before handing over

- *Sync Addressables* reports that Addressables already match the manifests.
- Analyze lists no font, atlas, config or material in two bundles. A small nested prefab or shader may stay.
- The game plays from Bootstrap through each scene, with **Use Existing Build** as the Play Mode script or in a player:
  the Editor's default mode does not read bundles, so it cannot show a bundle fault.
