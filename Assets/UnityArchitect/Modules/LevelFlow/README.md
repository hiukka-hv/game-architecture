# Level Flow

Create a flow per gameplay route. Route preparation calls StartAsync with the resolved
mode, displayed level number and content key. Resolve the initial selection through
the game catalog and saved progress before invoking the flow. The flow's owner calls and awaits
ExitAsync when releasing the route. Keep commands on the owner thread.

Subclass LevelFlowBase to supply gameplay hooks or AddressableLevelFlowBase to
instantiate level prefabs through the Resource module. Finish board setup in the
prepare hook and enable play in BeginGameplay. Report outcomes after StartAsync
completes and stop gameplay input when reporting an outcome. If preparation fails,
the flow releases any partial instance and RetryAsync reuses that selection. After a successful
command, the presenter can read State, Run and HasNext to present the result.

ILevelProgression commits wins idempotently using LevelRun.Id. Return the next
selection, or null when the mode is complete. A failed commit leaves the win
pending so RetryWinSaveAsync retries the same run without starting a new attempt.

Omit ILevelRevive to settle a loss immediately. Supply it per mode to offer
revival. The implementation owns game-specific recovery and returns true only
once the existing attempt can resume. Retry always starts a fresh attempt using
the selected content. RetryAsync and PlayAsync work while playing (for example from a pause popup), after a win,
after a win whose save failed (that win is then lost), after a loss and after a failed load; they return false while
loading, saving a win or awaiting revive.

A command cancelled by its caller while loading leaves the flow in LoadFailed after releasing the partial level, and
RetryAsync recovers. If ExitAsync fails while releasing, the run is kept so the owner can call ExitAsync again. AddressableLevelFlowBase
keeps a level instance that is not released yet, and HasPendingUnbind keeps it while bound content still owns cleanup.

## Level data

One level exports to and imports from one JSON document; the prefab stays the source of truth. A component under the
level root implements ILevelDataParticipant (or derives LevelDataBehaviour with a serializable data class) and
returns its own JSON from Capture. LevelData.Export collects every participant and fails on duplicate keys.
LevelData.ImportAsync applies a document: unknown keys, participants the file omits and failing participants are
reported in the result and the rest still apply. A LevelObjectId gives an object a key that survives renames.

Objects a level creates from prefab ids go under a LevelSpawnContainer. It is a container participant, so the
service does not visit its children; it stores each child's prefab id, local transform and own data, and recreates
them through a LevelPrefabCatalog asset (Create menu) and the Resource module. The catalog maps a prefab id to an
Addressable prefab and uses the asset GUID as the load key.
