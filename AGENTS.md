# Working in this repository

For every new request, follow [Workflow](Documentation/Workflow.md) from step 1. This file is the entry: what to
read, the rules that always hold, and the code rules. Templates and games built from this repository keep these
rules and add their own.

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
- Ask when a request can be read more than one way. A question gets an answer, not a fix.
- The core and the template stay generic: no game names, genre examples or game values; search the change for game
  words before committing. Per-game values (placements, tracking names, multipliers, timings such as a win delay)
  are config fields the game fills; never bake a game's value into a core or template default.
- Before changing anything other parts use (public API, saved data, serialized fields, GUIDs, config paths), find
  every user in the Shell, the template and the games, and name what must not change.
- Never change or commit work that is not part of the task; read the file list before every commit or release.
- Test what changed and every part that uses it; report what was not checked.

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
