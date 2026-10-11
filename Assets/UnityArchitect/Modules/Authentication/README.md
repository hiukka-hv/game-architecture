# Authentication

Provider-neutral account commands with a Unity Authentication implementation and
Unity Player Accounts (UPA) adapter. This module is independent of PlayerProgress,
Cloud Save and Game. Game owns provider visibility/order per platform, local
progress preservation, cloud draining, account transitions and load decisions.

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

## Composition and ownership

Replace one `IPlayerAuthenticationService` for the chosen authentication authority.
To keep Unity Authentication and add another login method, implement
`IUnityAuthenticationSignInProvider` and add a uniquely identified instance to
`UnityPlayerAuthenticationService`. For custom-server authentication, replace the
service through the domain interface; a Unity provider adapter is not required.
No enum or switch selects provider brands. Duplicate IDs, invalid identity context
and non-idle adapters are rejected before SDK subscriptions. Registered IDs are
lowercase dotted identifiers compatible with Game's provider catalog.

Assemblies: `UnityArchitect.Systems.Authentication` has no Unity or SDK references;
`UnityArchitect.Platforms.Unity.Authentication` references the domain, Threading,
Unity Authentication, Player Accounts and Services Core. The Editor-only
`UnityArchitect.Authentication.Tests` exercises these boundaries with fakes. All
three are explicitly referenced assemblies; there is no implicit Game binding.

The composition owner must initialize UGS through its GameFlow-owned startup,
verify the actual project/environment context and configure UPA settings. Then,
on the main thread, construct `UnityPlayerAccountsSignInProvider` with the borrowed
`IPlayerAccountService`, live `IMainThreadDispatcher` and the matching public Client
ID, and pass it to `UnityPlayerAuthenticationService` together with the borrowed
`IAuthenticationService`, dispatcher and exact project/environment IDs. The client
ID argument validates required configuration; it does not change or attest the
SDK settings. `UnityPlayerAccountsSignInProvider.GetConfiguredClientId()` reads the
SDK-owned Resources asset using Unity serialization; there is no game-owned copy.
An empty configuration must not be advertised as ready. The SDK's internal settings
schema and Resources name are version-bound and covered by the Editor comparison
fixture; they must be rechecked on package upgrades.

A service exclusively owns its provider instances after successful construction;
providers and the underlying SDK must not be shared with another command owner.
SDK services and dispatcher are borrowed and must outlive all owned work/cleanup.
Constructors do not initialize services or sign in. No MonoBehaviour, static
startup hook, global service locator, scene installer or UI is created here.

Call `SignInAsync(providerId, token)` only after any previous account has explicitly
signed out. Existing SDK sign-in is rejected with `RequiresSignOut`; cached SDK
state is not silently adopted by interactive sign-in. The optional
`IPlayerAuthenticationSessionRestorer` validates saved context and exchanges an existing
SDK session token through a separate command. Confirmed results contain only authority,
environment, subject and provider ID. Unity authority is `ugs/` plus project ID,
matching the existing cloud-read adapter's binding. The session is historical;
read `CurrentSession` again before using it. SDK sign-in/out, expiry and player-ID
events invalidate cached snapshots. Success also requires IsSignedIn,
IsAuthorized, non-expired state and nonempty PlayerId/access token.

`SignOutAsync` clears local provider sessions and UGS credentials with
`SignOut(true)`. It does not promise removal of browser cookies, native social
sessions or display of an account picker. Account linking, merging, silent guest
login and automatic progress changes are not implemented. Auth success alone
never authorizes copying a local guest save to an account or loading a cloud save.

## Cancellation and shutdown

Commands are serialized. A concurrent command returns `Busy`, or `CleanupPending`
when the active command has been canceled. Cancellation before launch has no SDK
side effects. Cancellation while SDK work remains returns `CleanupPending` to the
caller but retains the owned attempt. New commands remain blocked until the
provider outcome and UGS exchange actually settle; a late successful exchange is
cleaned up and cannot publish the canceled account. The final authorization check
and result publication share the owning-thread commit boundary. Cancellation
arriving after that commit does not retroactively undo a completed result.

The UPA adapter awaits both the browser launch task and the SignedIn/SignInFailed
callback before exchanging credentials. Either can finish first. It observes the
UGS exchange and removes callbacks only after settlement. Duplicate callbacks
within the owned attempt cannot initiate duplicate exchanges. The provider is
required to emit a terminal outcome for that attempt; it cannot identify arbitrary
out-of-protocol events from another SDK owner, so concurrent external SDK mutation
is prohibited.

Installed UPA has no public API to cancel and join its browser/token exchange.
Closing a browser tab, requesting cancellation or calling UPA SignOut does not
prove settlement. Therefore an unanswered browser flow can keep `IsBusy` and
`CloseAsync` pending indefinitely. A launch failure without a terminal callback
sets `RequiresRecovery` and retains the attempt. A later terminal callback can
settle it; otherwise recovery needs actual SDK/host lifetime teardown (for Editor
validation, end the owning Play Mode lifetime with the appropriate SDK/domain
reset). Do not create another wrapper over the same unsettled SDK or pretend a
timeout made it safe. This is an explicit SDK limitation, not a verified retry or
account-picker workflow.

`CloseAsync` permanently blocks commands, cancels intent, waits for owned work,
closes provider adapters and releases service subscriptions. Keep the dispatcher
alive until it completes. Repeated close returns the same task. Cleanup failure
is explicit `RecoveryRequired` or a failed close; terminal cleanup failures do not
automatically retry the entire operation. Do not treat a failed/pending close as
completed release. Only the service mutates the SDK; Game must save local progress
and stop/drain cloud consumers before requesting these identity transitions.

## Validation boundary

Focused Unity Edit Mode evidence: 49/49 tests passed on 2026-10-03 with zero
compiler errors/warnings. All three assemblies also compiled sequentially before
import. Source freshness, exact scope, authoring and metadata checks passed.
Fixtures cover domain
identity/result validation, configurable provider registration, SDK authorization,
explicit sign-out between accounts, cancellation, ordering, late callbacks,
cleanup and main-thread admission through controlled providers/dispatchers.
They never open a real browser, initialize UGS or call a remote service.

Game integration supplies GameFlow startup, persistent ownership, the Settings
account panel and guarded cloud save/load. The earlier module-only fixtures above
do not prove those integrations. Real Editor login requires configured SDK UPA
settings and provider acceptance. Google/Facebook/Apple implementations, device
behavior and a production custom-server implementation remain separate work.


## Game account panel and initialization

`UnityPlayerAuthenticationConfig` holds only the selected environment name.
The former serialized project/environment IDs and UPA Client ID have been removed;
this is a migration of the newly introduced configuration, not of player saves.
The linked project is captured from `Application.cloudProjectId`. UPA reads the
SDK-owned settings. Other provider factories do not require UPA configuration.
`UnityPlayerAuthenticationRuntime` owns initialization, command admission and close,
with a provider factory and injectable `IHost` seam. It refuses foreign SDK ownership
and checks that the captured linked project remains unchanged during initialization.

The runtime initializes UGS with the configured environment name. The SDK's
`IEnvironmentId` becomes available after authorization, so the service's environment
resolver runs only after successful sign-in. The first valid environment ID is pinned
for the service lifetime and rechecked before publication, while observing a session,
and on subsequent sign-ins. Missing/invalid or changed context cannot publish a
session. The runtime additionally compares the returned authority/environment with
its captured project and current SDK context. The existing constructor accepting an
explicit environment ID remains available for callers with verified configuration.
The SDK's public `IEnvironmentId` lives in an Internal namespace; this dependency
is isolated to the Unity adapter and requires revalidation after package changes.

The game binds this runtime through `PlayerAccountInstaller`, then starts it from
`InitializePlayerAccountGameFlowStep` after opening local progress. Optional account
failure does not stop local play. Settings > Account & progress opens a subpanel
with configured choices, identity, logout and return actions. The Game coordinator
consumes `IPlayerAuthenticationService`, so a custom authority can replace the
runtime and its startup/configuration together. Extend Unity provider registration
in composition and the host catalog/config; the UI has no provider-brand switch.

Historical setup before cloud-owned configuration (superseded below):

1. Link the Unity project under Project Settings > Services.
2. In Services > Authentication > Configure, open the Dashboard and configure the
   Unity Player Accounts provider (include PC for Editor testing). Refresh the
   provider list in the Editor; the installed SDK synchronizes its Client ID.
   Inspect Services > Unity Player Accounts > Configure if the ID remains missing.
3. Set an existing environment name in Game's UnityPlayerAuthenticationConfig.
   No project ID, environment ID or duplicate Client ID needs manual entry.
4. Enable the chosen provider for `editor` in GameLoginProviderConfig; the supplied
   asset already selects UPA for Editor. Other execution hosts are opt-in.
5. Enter through Bootstrap, open Settings and its account panel, sign in, sign out,
   then sign in with another account and check the displayed Player ID.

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


Prior account UI evidence, before configuration simplification (2026-10-03): **100/100 Edit Mode tests passed**, zero failed,
skipped or inconclusive cases and zero compiler errors/warnings. Five affected
assemblies also compiled locally in dependency order before import. Token
`d7c01d0afc6240b688145af2a4134b92`; source hash
`5c07f4737bcc8e2c51e4f41832c89c671b77aa2c80140de9b71cb07e4215bdc8`.
The source hash was rechecked after completion; request/active markers are absent.
All 52 changed files (plus two created folders) stay within the approved list;
20 new metadata GUIDs are unique. Authoring and diff hygiene checks passed.
This includes explicit-activation prefab integration, not a passing real Play Mode
or OAuth run. The earlier Play Mode timeout remains a separate open checkpoint.


Configuration simplification validation (2026-10-03): **114/114 Unity Edit Mode
tests passed**, zero failures, skipped/inconclusive cases, compiler errors or
warnings. Five affected assemblies compiled sequentially before the single import/test
batch. Token `be89ad40eb5c4a2f9c2673ba3e6437c8`; source hash
`b424b043ccba3b325322f8fc48f433b2ae7e93fcfdeea9e7e0e2a375a057b18c`.
Source identity was rechecked and request/active markers are absent. All 13 modified
files remain within this slice; metadata is preserved and unrelated work is unchanged.
Authoring and diff checks passed. This is local configuration and simulated lifecycle
evidence, not a real Dashboard refresh, nonempty provider login or Play Mode proof.


### Persistent account registration repair (2026-10-03)

The user's Play Mode failure reopened the application-startup conclusion. The
Editor log showed GameFlow failing because GamePlayerAccountService was absent.
Persistent.unity referenced component file ID 2045631232, but its MonoBehaviour
document was missing; the provider/config references were incorrectly attached to
the preceding Transform document. Restore the PlayerAccountInstaller document with
its existing script GUID and move those fields under their actual owner.

The earlier 100/114 passing Edit Mode cases did not prove Persistent scene
registration. A new preview-scene regression checks all component references, the
single enabled account installer, shared-scope placement, dependency and asset
references. A separate Play Mode startup case checks Bootstrap completion, shared
account resolution and the active Menu. Compiler and YAML-reference checks pass;
the automated Unity run is pending while the Editor is busy. Fresh runtime logs
show Persistent and Menu activation after the repair, which is narrower than a
completed automated startup test. The SDK settings changed by the user are retained.

The previous full Settings pointer-flow timeout remains open; startup verification
does not establish that separate UI flow, real OAuth or cloud save/load.


## Historical cloud-owned configuration migration (2026-10-04)

Historical authoring path (superseded by Current Game setup above):

1. Open Game/Configs/Services/Identity/PlayerProgressCloudSelectionConfig and assign
   one cloud asset. Persistent's PlayerAccountInstaller references this selection.
2. Open UnityCloudConfig. Its Login Providers list contains reusable login assets;
   order is the account UI order. The Unity authentication/environment asset is
   referenced here, not separately by the installer.
3. Open UnityPlayerAccountsLoginConfig to choose enabled execution hosts. It reads
   the SDK-owned Client ID. Configure/refresh that provider using Unity Services.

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

IPlayerLoginProvider returns a transient PlayerLoginCredential without referencing
UGS. UnityPlayerAccountsLoginProvider owns the browser flow only.
UnityAuthenticationLoginAdapter owns the chosen cloud's Unity credential exchange
and retains pending work through cancellation. Credentials are disposed after the
exchange and their string representation is redacted; disposal releases this
wrapper's reference, not a secure wipe of strings or the provider SDK's tokens.
The existing UnityPlayerAccountsSignInProvider is a compatibility composition over
these parts; new Game composition uses the neutral provider and explicit exchange.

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


Cloud configuration migration validation (2026-10-04): **181/181 Unity Edit Mode
tests passed**, zero compiler errors/warnings and zero failed/skipped/inconclusive
cases. Six affected assemblies compiled in dependency order. Token
`6984d78d398440fba44bb3eaebf1f3b1`; source hash
`24ad30b46c6df9f78bd457bc1ed83540e34e2475dac4411264c24dfc7ddad18f`.
The source identity was rechecked. This includes the actual imported Persistent
scene, two synthetic cloud consumers sharing a login asset, rejected unsupported
configuration, account/drain ordering, canceled and reentrant close, and existing
authentication/UI regressions. All 46 changed paths stay within scope; all 16 new
metadata identities are unique, and user SDK settings are preserved. Authoring
and diff hygiene checks pass without warnings. Actual browser login and cloud
save/load remain outside this proof.


Production startup verification (2026-10-04): the focused UnityTest
`Startup_WhenAccountInstallerComposed_ReachesMenuWithSharedAccountService` passed
**1/1**. It entered Play Mode, awaited actual Bootstrap startup, resolved the shared
GamePlayerAccountService, found the active Menu and completed teardown/ExitPlayMode.
Token `5a87dffaf688452790a0822c1a258efc`; current source hash
`0dbedad3062f006297d5ae66937031ae21ed30058a9a20fa170d549fb8bc21f5`.
Compiler diagnostics are zero; fresh exact NUnit XML and cleared automation markers
were verified. This closes the account-registration/startup host checkpoint for the
new cloud composition. Full Settings pointer interaction, real OAuth and cloud
save/load remain separate unverified workflows.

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


### Restoring sign-in after shutdown

The Game-owned Unity runtime now supplies `UnityAuthenticationSessionStore` to the
Unity authentication command owner. This store persists only authority, environment
ID, subject and provider ID, namespaced by linked project, configured environment
name and SDK profile. It contains no access token or session token. Unity's SDK
remains the credential owner. Direct service consumers without this optional store
retain the previous non-resumable shutdown behavior.

`CloseAsync` drains all owned work and stops the active SDK session while preserving
validated resumable credentials. Explicit `SignOutAsync` clears both SDK credentials
and the saved context. Canceled interactive sign-in never becomes a saved session.
A canceled restore drains its late response without publishing identity; a previously
valid cached session can remain available for a later restart/retry.

`RestoreSessionAsync` is an optional domain capability, forwarded by the selected
cloud runtime. It neither opens a provider browser nor creates an anonymous account:
the Unity implementation requires a cached token and passes `CreateAccount = false`
to the installed SDK's token-resume path. It validates subject, authority,
environment and configured provider before publication. Missing context/token returns
NoSavedSession; rejected credentials return SessionExpired; transient failures return
RestoreUnavailable, retain cached credentials and keep cloud access unavailable.
SDK command admission, draining and cancellation apply to restore as to sign-in.

Game startup attempts restore after initialization. During restoration login buttons
are hidden. A transient failure offers Retry or Sign out while local play continues.
Successful restore checks cloud and retains the existing explicit-load/deferral rule;
it never applies or uploads player progress merely because authentication succeeded.
Previously erased tokens cannot be recovered: users affected by the earlier
SignOut(true)-on-close behavior must sign in once after this update.

Automated acceptance covers recreated service/SDK state, the persisted metadata
store, explicit logout, account switching, network failure/retry, canceled and late
responses, invalid context and cloud consent. Actual provider process restart and
device behavior remain separate acceptance checks; see the latest plan/ledger for
source-bound results.
