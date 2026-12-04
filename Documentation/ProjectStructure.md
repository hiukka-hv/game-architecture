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
| `Assets/Game` | Application shell: composition, configuration, presentation and content up to the Menu. Gameplay comes from a [template branch](Templates.md). |
| `Tools` | Packaging (starter and package export), Editor automation bridge, public API inventory and source checks. Python tests pass (`Tools/UnityArchitect.Validation/check_source.py`); PublicApi snapshot drift and a clean-consumer import have not been checked in this pass. |

The project version file currently specifies Unity `6000.3.10f1`. This is a
configuration observation, not an import or compilation result.

No Unity Editor, device, provider, compilation or test run was performed for
this documentation batch. Existing tests and old generated reports are not
treated as fresh results.

## Remaining review

Review each module's public contracts, consumers, configuration, serialized
assets, lifecycle and tests before declaring it complete. Open items are in
`Documentation/Backlog.md`. Review packaging, clean consumer setup
and target device behavior separately.
