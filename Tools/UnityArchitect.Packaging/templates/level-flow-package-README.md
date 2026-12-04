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

## Level data

A level exports to and imports from one JSON document. Components under the level root implement
`ILevelDataParticipant`, or derive from `LevelDataBehaviour<TData>` to store a `[Serializable]` class through
`JsonUtility`. `LevelData.Export(root)` collects every participant; `LevelData.ImportAsync(root, json)` applies a
document and reports unknown keys, objects the file leaves out and failures without stopping. Add `LevelObjectId` for a
key that survives renames. Objects a level creates from prefab ids sit under a `LevelSpawnContainer`, which stores each
child's prefab id, local transform and own data, and recreates them through a `LevelPrefabCatalog` asset (Create menu).
