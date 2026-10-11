# Player Progress QA lookup gateway

The C# module is a read-only Cloud Code endpoint for the in-game **Modules > Player
Progress** dialog. The caller remains signed in to their own QA account. The
source player ID is an input, not an impersonated login. The response contains
complete saved progress envelopes; the client verifies profile identity,
version, content hash and envelope references with the ordinary Cloud Save codec.
The game validates registered section schemas before applying a distinct local
QA copy and restarting through Init. Exit restores the previous local profile.

## Configuration and deployment

Deployment and access grants are separate operations. The Editor automates build,
packaging, deployment and endpoint read-back; QA caller grants remain server-owned.

1. Open the lookup Inspector and use **Install Missing Tools**. Setup downloads
   .NET SDK 9 and UGS CLI 2 from official release metadata, verifies SHA-512/SHA-256,
   stages the installation and checks the executable before publishing it to the
   user-local tools folder. **Detect Installed Tools** reuses configured paths,
   the managed folder or PATH and checks versions without installing. Existing
   incompatible managed folders are preserved with an actionable error. Downloads
   and incomplete staging are removed on failure/cancel; a completed SDK is reused
   if CLI setup needs a retry. macOS uses the official x64 UGS CLI and requires
   Rosetta on Apple Silicon. Other platform artifacts are selected explicitly;
   unsupported architectures fail with a message instead of using the wrong file.
   Setup writes verified executable paths to machine-local preferences.
   Sign in
   with the CLI in your terminal using `ugs login --unity-hub` or an authorized service account;
   never put credentials in Unity assets. Open `UnityCloudCodeLookupConfig` through
   **Open Lookup Setup** on its cloud config. Choose the referencing cloud and
   confirm its configured environment. Set absolute executable paths on this
   machine, run **Check Tools and Build**, then **Build and Deploy Module**.
   The selected module is `PlayerProgressQa`, function `Lookup`. The confirmation
   shows the captured project, environment and module before any remote change.
2. Use trusted server tooling or Dashboard to create the **Protected Player
   Data** item `player_progress_qa_lookup` on the QA caller account. The gateway
   rejects absent, disabled, malformed or wrong-environment policies before
   reading any source player. Clients must not be granted protected-data writes.
3. Set the policy value as an object with `enabled: true`, the exact `projectId`
   and `environmentId`, and positive integer `limits`: `pages`, `keys`,
   `candidates`, `envelopeBytes`, `readBytes`, `responseBytes`, `timeoutMs`.
   Candidates cannot exceed 16, the existing envelope-head protocol limit.
   Choose budgets from measured snapshot sizes and deployed Cloud Code response
   and execution limits. Pages, keys and read bytes cover both discovery passes.
   The output budget includes the Cloud Code `output` wrapper. Exceeding a bound
   is a failed observation, never a truncated import. The client also enforces
   its cloud capacity and timing configuration independently.
4. Apply the project's access-control rules to the endpoint, and confirm an
   ordinary unauthorized account cannot call it successfully. No privileged
   token or service-account secret belongs in a config asset or device build.
5. Sign in as the authorized QA caller using the normal game login UI. Open
   Modules > Player Progress, enter the source ID, Fetch player data, explicitly
   choose a snapshot, then Use player copy. Confirm full settings and gameplay
   data after Init; edit/save locally, exit, and confirm the original profile.

The module reads the caller's protected grant, source key metadata, only progress
candidate values, then metadata again. All outgoing operations are GET; it
ignores pagination URLs and advances using validated ordered keys. A changed
write lock, missing page/item, invalid value, timeout or capacity failure returns
no partial entries. Backend failures are sanitized. Other clouds implement
`IPlayerProgressQaLookupProvider` and expose their factory on their own
`PlayerProgressCloudConfig`; they do not need Unity Cloud Code.

## Local validation and remaining gates

Run `dotnet test Tools/UnityArchitect.PlayerProgressQa/Module/Tests/PlayerProgressQa.Tests.csproj`
with `--artifacts-path` pointing outside the repository. This isolates generated
server artifacts from Unity. The previous JS source and tests remain a rollback
reference; the selected asset calls the C# module.
C# fixtures cover runtime dialog composition with a controlled alternate cloud,
input/context invalidation, cancellation/drain, complete envelope decoding and
QA Init transitions. These checks do not establish deployed endpoint access,
actual Android/iOS networking, touch keyboard interaction or target-device
performance. Those require a configured sandbox and device run.

Protocol version 1 response: `{ version, projectId, environmentId, playerId,
status, entries }`; status `Observed` permits entries `{ key, writeLock, payload }`.
Failures carry an empty entry list. Cloud Code wraps the result in `output`.

## Opt-in Editor runtime acceptance

`Game.PlayerProgress.Tests.PlayerProgressQaRestoreSandboxTests` exercises the real
Bootstrap, selected cloud, dialog action contracts, QA copy and Init route. It
requires an already authenticated QA caller, a local backup, and an independent
snapshot baseline. It does not create an account or call cloud save. Run it only
in an authorized sandbox after clearing local progress; the cloud save action
must remain unavailable while the new local profile awaits a cloud decision.

Create the machine-local `UserSettings/PlayerProgressQaRestore.json` with
`Authorized: true`, `ProjectId`, `EnvironmentId` (the environment UUID),
`CallerPlayerId`, `SourcePlayerId`, `BootstrapPath`, `BackupPath` and `BaselinePath`.
The baseline JSON uses `SnapshotId` and `Sections`; each section contains `Id`,
`SchemaVersion` and `PayloadBase64`. Capture that baseline independently from
Cloud Save before the test. Keep credentials out of both files and remove the
opt-in configuration after the run.

Run the exact explicit test
`Game.PlayerProgress.Tests.PlayerProgressQaRestoreSandboxTests.Lookup_WhenExistingPlayerAuthorized_RestoresAllSectionsThroughInitAndReturns`
with Unity Test Runner (the filesystem bridge's `unity-test-runner` backend is
supported). The test compares every section, live settings, scene replacement,
QA cloud-save unavailability and return to the previous profile. It preserves
the local QA copy and the existing backup, exits Play Mode and restores the
previous play-mode startup scene. Independently compare the cloud envelope and
write lock after the run. This is runtime/provider evidence; it does not certify
mouse/touch interaction, rendering or device networking.

## Build and deployment behavior

The module targets .NET 9 and publishes for linux-x64 with ReadyToRun. The Editor
packages DLLs, dependencies and the dependency manifest at the root of a `.ccm`
archive, checks the 10 MiB limit, then invokes UGS CLI with explicit project and
environment arguments. It never uses `--reconcile` or changes global CLI defaults.
Build artifacts live in a temporary workspace and are deleted after the operation.
Executable paths and timeout are machine-local Editor preferences.

Only one operation can run at once. Cancel, closing the Inspector, entering Play
Mode or an assembly reload cancels the local operation. Cancellation after deploy
starts does not undo a server write: the Inspector reports an uncertain result
and requires checking the target module before retrying. A successful deploy must
also read back a specification exposing `Lookup`. That proves endpoint presence,
not caller authorization or successful player-data import. Build-only does not
write to the server.

The module retains conservative policy ceilings of 2 MiB response and 15 seconds
execution. These are application policy limits, not a claim about C# service
maximums. Pages, keys and read bytes include both discovery passes; no partial
snapshot is imported when any bound is exceeded. Large snapshots need a separately
verified lookup protocol, rather than silently raising client capacity.

The Inspector lists referencing clouds, project and environments, and keeps
serialized route editing Undo-aware. Runtime Player ID input stays in the game
dialog. Other cloud providers own their own lookup config and implementation.

Official references:
[Module structure](https://docs.unity.com/en-us/cloud-code/modules/how-to-guides/module-structure),
[Module packaging](https://docs.unity.com/en-us/cloud-code/modules/how-to-guides/package-code),
[Module REST invocation](https://docs.unity.com/en-us/cloud-code/modules/how-to-guides/run-modules/rest-api),
[UGS CLI deploy](https://docs.unity.com/en-us/services-cli/2.0.0/manual/general/base-commands/deploy),
[Cloud Save protected player data](https://docs.unity.com/en-us/cloud-save/concepts/player-data).
