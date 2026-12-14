# Player account and cloud composition (Game)

How the Game application composes `UnityArchitect.Authentication` with its cloud and progress features. The reusable
module is described in `Assets/UnityArchitect/Modules/Authentication/README.md`.

## Current Game setup

1. Link the Unity Services project in Project Settings > Services.
2. Assign a `PlayerCloudConfig` to Persistent's `PlayerAccountInstaller` and choose
   its cloud asset. No selected cloud keeps local play available.
3. On `UnityCloudConfig`, assign `UnityPlayerAuthenticationConfig` and select the
   environment from the Services-backed Inspector list. An unavailable list keeps
   the stored value visible; it does not attest remote configuration.
4. Add typed login assets to the cloud's login entries and choose platforms there.
   Reuse a login asset across clouds only when each cloud has the required
   credential exchange. UPA uses SDK-owned Client ID settings; configure/refresh
   it in Unity Services instead of copying the ID into a second game asset.
5. Start through Bootstrap/GameFlow. Use the account panel to sign in/out. Cached
   session restoration is optional and does not itself authorize loading or saving.
   The progress coordinator checks cloud data, asks before import and restarts the
   configured initial route. Deferring a cloud load blocks cloud writes.
6. Configure cloud capacity, timing, optional auto-save and optional QA lookup on
   their owning cloud assets. QA lookup and deployment are separate from login.

For another authentication authority, replace `IPlayerAuthenticationService` and
its Game-owned runtime/composition. For an additional login on Unity cloud, supply
an `IPlayerLoginProvider` config and a `UnityCloudLoginExchangeConfig`. Platform
capability must be supported by both credential acquisition and exchange.
Real provider/browser/device acceptance remains separate from local fixture proof.
See the public API ledger and PlayerProgress plan for source-bound test history.

## Binding and account panel

The game binds this runtime through `PlayerAccountInstaller`, then starts it from
`InitializePlayerAccountGameFlowStep` after opening local progress. Optional account
failure does not stop local play. Settings > Account & progress opens a subpanel
with configured choices, identity, logout and return actions. The Game coordinator
consumes `IPlayerAuthenticationService`, so a custom authority can replace the
runtime and its startup/configuration together. Extend Unity provider registration
in composition and the host catalog/config; the UI has no provider-brand switch.

## Configuration checks

Editor composition checks the linked project, selected name and SDK Client ID.
Build validation rejects invalid project/name configuration when UPA is configured.
Blank optional SDK configuration keeps local play/build available and disables
sign-in with the settings location. The environment name is validated locally for
presence/format boundaries, not attested against Dashboard: an absent remote
mapping is an SDK initialization/sign-in failure. The existing `sandbox` name still
requires remote verification. SDK settings remain unchanged in this slice.
Configuration changes require a fresh owning session; the global SDK is not reset
or silently adopted by another runtime instance.

Local progress is checkpointed before each explicit identity change. Login/logout
never loads, uploads or changes the current progress profile. The account panel can
cancel intent while the persistent owner retains SDK cleanup. Closing the browser
alone is not completion. Real OAuth, browser account switching, device behavior,
cloud save/load and arbitrary-player lookup remain separate acceptance boundaries.


Account UI budget: target 60 FPS (16.7 ms/frame) on a selected target device; no
device timing or allocation profile has been collected for this slice. The visible
panel checks state once per second, stops that observation when hidden, and updates
provider rows in place. This is an implementation choice, not a performance claim.

## Cloud configuration

Create another cloud config implementation to supply its supported exchanges,
initialization/authentication owner and progress backend factory. Assign that cloud
to the selection to use it on the next application lifetime. There is no live
backend migration or automatic data copy when the selection asset changes.
The same PlayerLoginProviderConfig can be referenced by multiple cloud assets;
each creates its own runtime login instance. The cloud must implement an exchange
for that provider. Missing references, duplicate providers, unsupported pairs and
invalid host selections are authoring errors shown in the cloud Inspector and
rejected before runtime composition/build. This slice ships Unity cloud + UPA;
Google/Facebook/native SDKs and a real custom-server implementation are not added.

PlayerCloudRuntime owns the selected authentication and lazy progress reader. It
registers behind IPlayerProgressCloudSession, creates no reader merely on sign-in,
and closes/drains the old reader before changing account or shutting down. Cloud
reader failures block identity transition. UI login choices derive only from the
selected cloud and current execution host. Missing cloud selection permits local
play with no cloud login choices. At this historical checkpoint the cloud writer and load/apply UI were unfinished.
They are now implemented by the guarded progress coordinator; use the current
setup above and the PlayerProgress documentation.

Legacy GameLoginProviderConfig and its selection overload remain for existing API
callers/tests only. Its global asset and Create Asset menu were removed. Remove this
compatibility API after downstream callers migrate to cloud-owned assets; do not add
new production paths to it. Existing player saves are untouched.

### Game cloud configuration and cancellation update

Game now selects `PlayerCloudConfig`. Cloud-owned login entries select platforms
independently while reusing provider assets. The Unity environment Inspector reads
the public Services Editor environment list and preserves an unverified current
selection when offline. It does not duplicate Client IDs or change Dashboard state.

The account UI hides login choices when signed in, checks cloud before offering
load/save, and offers cancellation. Canceling a UI wait or its two-minute deadline
never releases the underlying SDK ownership early. UPA browser closure without a
terminal callback can require provider recovery; actual browser/device evidence
remains necessary. Cloud loads require confirmation and route restart; authentication
alone does not authorize a progress upload.
