# Working in this repository

This file is the entry: the steps of every request, what to read, the rules that always hold, and the code rules.
Templates and games built from this repository keep these rules and add their own. Repository rules win over
skills, memory and habit when they disagree.

## Every request

1. Classify, change nothing: kind, parts, and whether [Capabilities](Documentation/Capabilities.md) already has it.
   Restate it in one or two lines; ask when it reads more than one way. A question gets an answer, not a fix.
2. Read the rules of each part (its README, the table below) and trace the real code and every user of it (Shell,
   template, games). Say what was read and what is still a guess; do not act on a guess.
3. Plan with evidence (file and line, output) and how it will be checked. Wait for approval of a core, template or
   shared change, a deletion or a large change.
4. Change only the approved scope.
5. Verify: `Tools/UnityArchitect.Automation/find_tests.py` for the tests of the change and of its users, then
   `Tools/UnityArchitect.Validation/check_source.py`. Report what ran, what failed and what was not checked.
6. Finish: the part's README, Capabilities, changelog. Commit only when the user approves, per part, with
   explicit paths; push only when asked.

The depth of each step per kind of request is in [Workflow](Documentation/Workflow.md).

## What to read

| When you touch | Read first |
| --- | --- |
| Anything | [Capabilities](Documentation/Capabilities.md): what the core and the template already give |
| `Assets/Game` (Shell, a template or a game folder) | [Assets/Game/AGENTS.md](Assets/Game/AGENTS.md), required |
| A module, a Shell part or a template part | its README, in the shape of [Module README template](Documentation/ModuleReadme.md) |
| Layers, dependencies, startup | [Architecture](Documentation/Architecture.md) |
| Template branches and extension points | [Templates](Documentation/Templates.md) |
| New or renamed folders, assets, identifiers | [Naming](Documentation/Naming.md) |
| Serialized ids, keys, routes, addresses | [Inspector Fields](Documentation/InspectorFields.md) |
| A UI, Shop, reward or tutorial part | [Reusable Parts](Documentation/ReusableParts.md) |
| A screen, popup or HUD from a mockup | [UI Layout](Documentation/UILayout.md): canvas reference, anchors, safe area, several sizes |
| Running Unity tests | [Automation](Tools/UnityArchitect.Automation/README.md): `unity_slots.py` with a session name of its own |
| Package releases | [Packaging](Tools/UnityArchitect.Packaging/README.md) |
| Code search, when asked | [Graphify](Graphity/README.md) and [its skill](Graphity/SKILL.md) |

## Always

- Never guess. Every cause, proposal or "done" rests on evidence: code read, test or log output, a measurement, the
  documentation of the installed version. Say what is a guess; do not act on it.
- The core and the template stay generic: no game names, genre examples or game values; search the change for game
  words before committing. Per-game values (placements, tracking names, multipliers, timings such as a win delay)
  are config fields the game fills; never bake a game's value into a core or template default.
- Before changing anything other parts use (public API, saved data, serialized fields, GUIDs, config paths), find
  every user in the Shell, the template and the games, and name what must not change.
- Never change or commit work that is not part of the task; read the file list before every commit or release.

## Code rules

- Format by `.editorconfig`: lines up to 120 characters (over 140 is a defect), methods about 60 lines, files about
  500 lines (a cohesive class up to about 800, see [Architecture](Documentation/Architecture.md)), nesting up to 4
  levels. Do not wrap a call or declaration that fits on one line. A long partial class is still one class: split by
  responsibility.
- One responsibility per class; depend on contracts the owner exposes. No interface with a single implementation
  and no boundary.
- A Unity or vendor default file (such as `AndroidManifest.xml`) starts from the default unchanged; only add lines.
- Comments explain contracts only on interfaces and abstract or base classes. Ordinary classes, their methods and
  fields get no comments; a one-line comment inside a method stays only where the code cannot say why (a frame
  wait, an ignored cancel). Remove other comments when a part is audited.
