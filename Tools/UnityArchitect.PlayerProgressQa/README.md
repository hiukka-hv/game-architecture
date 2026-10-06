# Player Progress QA lookup gateway

This script is a read-only Cloud Code endpoint for the in-game **Modules > Player
Progress** dialog. The caller remains signed in to their own QA account. The
source player ID is an input, not an impersonated login. The response contains
complete saved progress envelopes; the client verifies profile identity,
version, content hash and envelope references with the ordinary Cloud Save codec.
The game validates registered section schemas before applying a distinct local
QA copy and restarting through Init. Exit restores the previous local profile.

## Configuration and deployment

Deployment and access grants are separate operations; this source does not
perform them. In the intended sandbox environment:

1. Deploy `PlayerProgressLookup.js` as a JavaScript API script, with the required
   String parameter `playerId`. Use the deployed script name in Unity Cloud
   Config > QA Lookup > Script Name. Blank disables only the lookup capability.
2. Use trusted server tooling or Dashboard to create the **Protected Player
   Data** item `player.progress.qa.lookup` on the QA caller account. The gateway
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

The script reads the caller's protected grant, source key metadata, only progress
candidate values, then metadata again. All outgoing operations are GET; it
ignores pagination URLs and advances using validated ordered keys. A changed
write lock, missing page/item, invalid value, timeout or capacity failure returns
no partial entries. Backend failures are sanitized. Other clouds implement
`IPlayerProgressQaLookupProvider` and expose their factory on their own
`PlayerProgressCloudConfig`; they do not need Unity Cloud Code.

## Local validation and remaining gates

Run `node --test Tools/UnityArchitect.PlayerProgressQa/PlayerProgressLookup.test.js`.
C# fixtures cover runtime dialog composition with a controlled alternate cloud,
input/context invalidation, cancellation/drain, complete envelope decoding and
QA Init transitions. These checks do not establish deployed endpoint access,
actual Android/iOS networking, touch keyboard interaction or target-device
performance. Those require a configured sandbox and device run.

Protocol version 1 response: `{ version, projectId, environmentId, playerId,
status, entries }`; status `Observed` permits entries `{ key, writeLock, payload }`.
Failures carry an empty entry list. Cloud Code wraps the result in `output`.

Official references:
[Cloud Code REST invocation](https://docs.unity.com/en-us/cloud-code/scripts/how-to-guides/run-scripts/rest-api),
[service-token cross-player access](https://docs.unity.com/en-us/cloud-code/scripts/how-to-guides/token-support),
[Cloud Save protected player data](https://docs.unity.com/en-us/cloud-save/concepts/player-data).

## Unity deployment readiness

Unity script names require 1–50 ASCII letters, digits, underscores or dashes.
When deploying through Dashboard, explicitly add the required String `playerId`
parameter: Dashboard does not parse in-script parameter declarations.

The JavaScript service currently limits output to 2 MiB and execution to 15
seconds. The protected policy cannot exceed those ceilings; the deadline counts
the authorization read and each source request uses the remaining budget.
Reserve time for response serialization when choosing the policy timeout.
Snapshots beyond the deployed output budget fail without partial import; the
ordinary Cloud Save capacity configuration does not raise the Cloud Code limit.
A larger-snapshot lookup would need another provider strategy or a separately
verified chunked protocol.

References: [script structure](https://docs.unity.com/en-us/cloud-code/scripts/how-to-guides/script-structure),
[JavaScript limits](https://docs.unity.com/en-us/cloud-code/scripts/reference/limits).
