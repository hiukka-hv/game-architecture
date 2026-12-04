# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.resource@0.1.0-beta.3`.

Level Flow registers no service and owns no configuration asset.

## Adoption

Create one flow per gameplay route by deriving from `LevelFlowBase`, or from `AddressableLevelFlowBase` to
instantiate level prefabs through the Resource module. Supply an `ILevelProgression` that commits wins by run ID and
returns the next selection, and an `ILevelRevive` for modes that offer revival. Call every command on the owning
thread and await `ExitAsync` when the route is released.
