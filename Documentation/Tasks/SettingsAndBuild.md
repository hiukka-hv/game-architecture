# Project settings and builds

## When

A change to `ProjectSettings` (player, quality, tags and layers, physics), to a platform file (`AndroidManifest.xml`,
`Info.plist`), to an SDK's settings, or a player build.

## What already exists

- New project setup: `ShellProjectSetup` puts Bootstrap first in Build Settings and syncs Addressables
  ([Shell](../../Assets/Game/Shell/README.md#new-project-setup)).
- Mobile import and texture formats: [Optimization](../../Assets/UnityArchitect/Modules/Optimization/README.md#mobile-setup).
- What a game edits in place: `ProjectSettings/**`, `Packages/manifest.json`, `Assets/StreamingAssets/**`,
  `Assets/AddressableAssetsData/**` ([Templates](../Templates.md#what-a-game-may-change)).
- Before a release: the Backlog's release list (bundle id, company, cloud project, provider files, licenses).
- Package releases are a separate task: [Packaging](../../Tools/UnityArchitect.Packaging/README.md).

## Steps

1. Change settings in the Editor's Project Settings window (B5); a sorting or physics layer added for C19 is named
   in the change's description.
2. A Unity or vendor default file starts from its default and only gains lines (B3).
3. Provider files and keys (`google-services*.json`, keystores, SDK keys) are named by path only, never printed,
   copied into chat or committed from a new source without the user's word.
4. A player build is made by the user in the Editor until a build command exists; the report lists what only a
   device can check (ads, purchases, notifications, cloud save, performance).
5. `check_source.py`; the tests from `find_tests.py` for code that reads the setting.

## Rules

A4, B3, B5, C19.

## Check before handing over

- The diff of `ProjectSettings` holds only the intended lines.
- The device checks the user still has to run are listed.
