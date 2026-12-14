# Game player progress

How the reference game uses the PlayerProgress module (`Assets/UnityArchitect/Modules/PlayerProgress`).
The module owns the typed local session, the durable journal and the cloud adapters; this game owns
the policy described here.

- **Confirmed cloud load:** before applying cloud progress the game asks the player, saves a unique
  local backup, then restarts the configured InitialRoute. Choosing "Later" keeps local play and blocks
  cloud writes.
- **Auto-save:** uses the same guarded coordinator and defaults to off.
- **Timing:** edit **Unity Player Progress Cloud Config > Timing** (read deadline, upload deadline and
  request poll interval). The config captures immutable options when its runtime is created; later edits
  apply to newly created runtimes. Missing timing configuration uses the module defaults (30 s read,
  30 s upload, 100 ms poll).
- **Sandbox and QA:** live cloud tests are tagged `LiveSandbox` and excluded from batch runs.
