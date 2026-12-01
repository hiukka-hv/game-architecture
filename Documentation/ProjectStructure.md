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
| `Assets/UnityArchitect/Providers` | Shared SDK integration, including Firebase and AppLovin MAX. |
| `Assets/Game` | Reference game composition, configuration, presentation, content and gameplay. |
| `Tools` | Existing automation, packaging, documentation, API inventory and validation tools. Their current usability has not been established. |

The project version file currently specifies Unity `6000.3.10f1`. This is a
configuration observation, not an import or compilation result.

No Unity Editor, device, provider, compilation or test run was performed for
this documentation batch. Existing tests and old generated reports are not
treated as fresh results.

## Remaining review

Review each module's public contracts, consumers, configuration, serialized
assets, lifecycle and tests before declaring it complete. Reconcile the existing
documentation and validation tools with the deleted agent infrastructure before
depending on their reports. Review packaging, clean consumer setup and target
device behavior separately.
