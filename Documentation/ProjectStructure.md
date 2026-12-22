# Project Structure

This is a bounded map of current source, not a full dependency audit or a claim
of runtime verification. Responsibilities and flows are in [Architecture](Architecture.md).
Inspect the current source, asmdefs and serialized assets before changing a
specific component.

## Project layout

| Location | Source responsibility |
| --- | --- |
| `Assets/UnityArchitect/Foundation/Core` | Core application, DI and modules, plus separate Editor tooling. |
| `Assets/UnityArchitect/Foundation/Platforms/Unity/Bootstrap` | Unity bootstrap host and application composition boundary. |
| `Assets/UnityArchitect/Foundation/GameFlow` | Startup pipeline, conditions, steps and Unity integration. |
| `Assets/UnityArchitect/Modules` | Reusable capabilities with domain, Unity, Editor and provider code as applicable. |
| `Assets/UnityArchitect/Providers` | SDK integrations: Adjust, AppLovin MAX, Firebase. |
| `Assets/Game/Shell` | Application shell: composition, configuration, presentation and content up to the Menu. A template adds its own folder on its branch ([Templates](Templates.md)). |
| `Documentation` | Workflow, capabilities, architecture, naming and the other repository-wide rules. |
| `Tools/UnityArchitect.Automation` | Editor automation and parallel test slots (`unity_automation.py`, `unity_slots.py`). |
| `Tools/UnityArchitect.Packaging` | Bundles released to the `upm` branch, package export and the starter. |
| `Tools/UnityArchitect.Templates` | Scaffolding and branch checks for templates. |
| `Tools/UnityArchitect.PublicApi` | Inventory of the public API surface. |
| `Tools/UnityArchitect.Validation` | Source checks run by CI (`check_source.py`) and Unity test runs. |

Unity `6000.3.10f1` (`ProjectSettings/ProjectVersion.txt`). Games install the core and a template as packages
([Packaging](../Tools/UnityArchitect.Packaging/README.md)). Open work is in [Backlog](Backlog.md).
