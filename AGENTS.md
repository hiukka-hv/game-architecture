# Working in this repository

This file is the entry: the steps of every request, what to read, the rules that always hold, and the code rules.
Templates and games built from this repository keep these rules and may add their own; they never loosen one.
Repository rules win over skills, memory and habit when they disagree.

## Every request

1. Classify, change nothing: kind, parts, and whether [Capabilities](Documentation/Capabilities.md) already has it.
   Restate it in one or two lines; ask when it reads more than one way. A question gets an answer, not a fix. A
   reply answers the last question still waiting; when it is unclear which, ask.
2. Read the rules of each part (its README, the table below) and trace the real code and every user of it (Shell,
   template, games). Say what was read and what is still a guess; do not act on a guess.
3. Plan from what step 2 found, in the shape in [Workflow](Documentation/Workflow.md#3-plan): the table of parts (each
   with its folder, script and prefab, config fields, how it connects, its kinds), what changes, who is affected, how
   it is checked, docs and commits. Wait for approval of a core, template or shared change, a deletion or a large
   change; anything outside the approved plan waits for approval again.
4. Change only the approved scope.
5. Verify: `Tools/UnityArchitect.Automation/find_tests.py` for the tests of the change and of its users, then
   `Tools/UnityArchitect.Validation/check_source.py`. Compare the diff with the table of parts, row by row. Report what
   ran, what failed, what differs from the plan and what was not checked.
6. Finish: the part's README, Capabilities, changelog. Commit only when the user approves, per part, with
   explicit paths; push only when asked.

The depth of each step per kind of request is in [Workflow](Documentation/Workflow.md).

## What to read

| When you touch | Read first |
| --- | --- |
| Anything | [Capabilities](Documentation/Capabilities.md): what the core and the template already give |
| A scene, prefab, asset, `ProjectSettings` or `.meta` file | [Changing Unity files](Documentation/Tasks/UnityFiles.md) |
| A new prefab, widget, level or Prefab Variant | [Prefabs](Documentation/Prefabs.md) (split, reuse, where a value is set), then [Making a prefab or widget](Documentation/Tasks/Prefab.md) |
| A script on a prefab: `Update`, `enabled`, showing and hiding, events, async | [Unity Scripts](Documentation/UnityScripts.md) |
| A config or a tuning value | [Adding a config or a tuning value](Documentation/Tasks/Config.md) |
| A sprite, collider or other world object | [Making world objects](Documentation/Tasks/World2D.md) |
| A particle, sound, vibration or other feedback | [Making effects and feedback](Documentation/Tasks/Effects.md) |
| A Spine skeleton, an Animator or a move in code | [Making animation](Documentation/Tasks/Animation.md) |
| New sprites, textures, fonts, materials, sounds or music | [Adding art and audio](Documentation/Tasks/ArtAndAudio.md) |
| A scene | [Adding or changing a scene](Documentation/Tasks/Scene.md) |
| `ProjectSettings`, platform files, SDK settings, a build | [Project settings and builds](Documentation/Tasks/SettingsAndBuild.md) |
| Compiling, tests, logs, Play Mode, profiling | [Running, debugging and measuring](Documentation/Tasks/RunAndDebug.md) |
| A menu item, window, drawer or Editor command | [Making an Editor tool](Documentation/Tasks/EditorTool.md) |
| `Assets/Game` (Shell, a template or a game folder) | [Assets/Game/AGENTS.md](Assets/Game/AGENTS.md), required |
| A module, a Shell part or a template part | its README, in the shape of [Module README template](Documentation/ModuleReadme.md) |
| Layers, dependencies, startup | [Architecture](Documentation/Architecture.md) |
| A feature, or how one is split into parts | [Features](Documentation/Features.md): small parts, one variant per class, added or removed by their own files |
| Template branches and extension points | [Templates](Documentation/Templates.md) |
| New or renamed folders, assets, identifiers | [Naming](Documentation/Naming.md) |
| Serialized ids, keys, routes, addresses | [Inspector Fields](Documentation/InspectorFields.md) |
| A new shared part, or moving a part to the core | [Reusable Parts](Documentation/ReusableParts.md) |
| A screen, popup or HUD, or a layout change | [Making a screen or HUD](Documentation/Tasks/UIScreen.md), [Making a popup](Documentation/Tasks/Popup.md) for a popup; [UI Layout](Documentation/UILayout.md) (canvas, anchors, safe area, several sizes), [popup standard](Assets/UnityArchitect/Modules/UINavigation/README.md#popup-prefab-standard), [Inspector Fields](Documentation/InspectorFields.md) |
| Ads, purchases, rewards, revenue | Shell [Advertising](Assets/Game/Shell/Persistent/Runtime/Advertising/README.md), [IAP](Assets/Game/Shell/Persistent/Runtime/IAP/README.md), [Rewards](Assets/Game/Shell/Persistent/Runtime/Rewards/README.md), [Tracking](Assets/Game/Shell/Persistent/Runtime/Tracking/README.md); trace the path end to end |
| Saved data, progress, settings | [Save](Assets/UnityArchitect/Modules/Save/README.md), Shell [PlayerProgress](Assets/Game/Shell/Persistent/Runtime/PlayerProgress/README.md): keys, schema versions, migrations |
| Assets, Addressables | [Grouping Addressable assets](Documentation/Tasks/Addressables.md), [Naming](Documentation/Naming.md), [Addressables Sync](Assets/Game/Shell/Editor/Addressables/README.md) |
| Startup steps | [Startup flow](Assets/Game/Shell/README.md#startup-flow), [GameFlow](Assets/UnityArchitect/Foundation/GameFlow/README.md) |
| Running Unity tests | [Automation](Tools/UnityArchitect.Automation/README.md): `unity_slots.py` with a session name of its own |
| Package releases | [Packaging](Tools/UnityArchitect.Packaging/README.md) |

## Rule codes

Every rule has a code, a letter for its document and a number in order; plans and reports cite the codes.

| Code | Rules |
| --- | --- |
| A, B | This file: Always, Code rules |
| C | [Assets/Game/AGENTS.md](Assets/Game/AGENTS.md) |
| D | [Naming](Documentation/Naming.md) |
| E | [Inspector Fields](Documentation/InspectorFields.md) |
| F | [UI Layout](Documentation/UILayout.md) |
| G | [Reusable Parts](Documentation/ReusableParts.md) |
| H | [Features](Documentation/Features.md) |
| I | [Architecture](Documentation/Architecture.md) |
| J | [Templates](Documentation/Templates.md) |
| K | [Prefabs](Documentation/Prefabs.md) |
| L | [Unity Scripts](Documentation/UnityScripts.md) |

Each rule has one owner document; another document points to its code instead of repeating it.

## Always

- **A1** Never guess. Every fact comes from the project: code or an asset with its file and line, the output of a command,
  test or measurement run now, a log, a repository doc checked against the code, or the documentation of the
  installed package version. Memory and habit are not evidence. A statement without a source is marked unchecked
  and is not acted on.
- **A2** The core and the template stay generic: no game names, genre examples or game values; search the change for game
  words before committing. Per-game values (placements, tracking names, multipliers, timings such as a win delay)
  are config fields the game fills; never bake a game's value into a core or template default.
- **A3** Before changing anything other parts use (public API, saved data, serialized fields, GUIDs, config paths), find
  every user in the Shell, the template and the games, and name what must not change. Code users come from
  `find_tests.py`, prefab, scene and asset users from `find_references.py`; pass each template or game checked out
  next to this repository with `--also`.
- **A4** Never change or commit work that is not part of the task; read the file list before every commit or release.
- **A5** Existing code that breaks a rule is not a model: new and changed code follows the rule.

## Code rules

- **B1** Format by `.editorconfig`: lines up to 120 characters (over 140 is a defect), methods about 60 lines,
  nesting up to 4 levels. Do not wrap a call or declaration that fits on one line. A class, all its partial files
  together, is reviewed at about 500 lines: split it by responsibility, or keep it whole up to about 800 when it is
  one cohesive behavior and the plan says so. Over 800 is split.
- **B2** One responsibility per class; depend on contracts the owner exposes. No interface with a single implementation
  and no boundary. A feature is split into parts as [Features](Documentation/Features.md) says.
- **B3** A Unity or vendor default file (such as `AndroidManifest.xml`) starts from the default unchanged; only add lines.
- **B4** Comments explain contracts only on interfaces and abstract or base classes. Ordinary classes, their methods and
  fields get no comments; a one-line comment inside a method stays only where the code cannot say why (a frame
  wait, an ignored cancel). Remove other comments when a part is audited.
- **B5** Change a scene, prefab, asset or `ProjectSettings` file through the Unity Editor: an Editor command, a
  reviewed Editor tool or by hand in the Editor. Its YAML is for reading; write it by hand only for a value no
  command sets yet, as [Changing Unity files](Documentation/Tasks/UnityFiles.md) says.
- **B6** A new `.meta` comes from Unity or from a reviewed tool that gives it a new GUID; never copy a `.meta`.
- **B7** Never merge a scene or prefab line by line: when two branches changed one, keep one side and redo the other's
  change in the Editor.
