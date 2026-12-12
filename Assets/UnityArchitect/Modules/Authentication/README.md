# Authentication

Provider-neutral account commands with a Unity Authentication implementation and a Unity Player Accounts (UPA)
adapter. The module is independent of PlayerProgress, Cloud Save and Game: it answers "who is the player" and never
loads, saves or uploads progress. The Game application composes it; its own setup is described in
`Assets/Game/Shell/Persistent/Runtime/Identity/README.md`.

## Class map

| Class | Role |
|---|---|
| `IPlayerAuthenticationService` | Commands: sign in, sign out, close; current session, busy and recovery state |
| `IPlayerAuthenticationSessionRestorer` | Optional capability: restore an existing session without UI |
| `IPlayerAuthenticationSessionObserver` | Optional capability: `SessionChanged` hint, so UI reads `CurrentSession` again instead of polling |
| `IPlayerLoginProvider`, `PlayerLoginCredential` | Acquire an external credential (transient, redacted, never serialized) |
| `PlayerAuthenticationSession`, `PlayerAuthenticationResult`, `PlayerAuthenticationOutcome` | Credential-free identity and command outcomes |
| `UnityPlayerAuthenticationService` | Runs the commands on the Unity Authentication SDK, serialized and cancellation-safe |
| `UnityPlayerAuthenticationRuntime` | Initializes Unity Services, takes ownership of the SDK, closes it |
| `IUnityAuthenticationSignInProvider` | Attach point for an additional sign-in method inside the Unity authority |
| `UnityPlayerAccountsSignInProvider` | Compatibility composition of the two classes below |
| `UnityPlayerAccountsLoginProvider` | UPA browser flow only; returns a credential |
| `UnityAuthenticationLoginAdapter` | Exchanges a credential for a Unity Authentication session |
| `UnityAuthenticationSessionStore` | Persists identity metadata (no tokens) so a session can be restored after restart |
| `UnityPlayerAuthenticationConfig` | The selected Unity Services environment name |

## Quick start

There is no `AuthenticationModule`: the runtime must be created on the main thread after Unity Services is
initialized by the application's startup flow, so the composition owner builds and registers it.

```csharp
// Main thread, after the application's startup flow has prepared Unity Services.
var authentication = new UnityPlayerAuthenticationRuntime(
    config,                                   // UnityPlayerAuthenticationConfig: environment name
    dispatcher,                               // IMainThreadDispatcher
    sdk => new IUnityAuthenticationSignInProvider[] { /* sign-in providers for this authority */ });
await authentication.InitializeAsync();       // implements IPlayerAuthenticationService

PlayerAuthenticationResult result = await authentication.SignInAsync("unity.player.accounts", token);
if (result.Outcome == PlayerAuthenticationOutcome.SignedIn)
{
    string subject = result.Session.SubjectId;   // read CurrentSession again before reuse
}

await authentication.SignOutAsync();
await authentication.CloseAsync();               // on shutdown; may stay pending if the SDK cannot cancel
```

`SessionChanged` (from `IPlayerAuthenticationSessionObserver`, implemented by the Unity service and runtime) is raised
after a command finishes and after the SDK reports sign-in, sign-out, expiry or a player change. It is a hint, so read
`CurrentSession` again; a failing subscriber is reported and does not affect the command.

`SignInAsync` requires a previous account to have signed out first (`RequiresSignOut`). Authentication success never
authorizes copying or loading progress.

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

## Environment and runtime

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

## Login providers and credentials

IPlayerLoginProvider returns a transient PlayerLoginCredential without referencing
UGS. UnityPlayerAccountsLoginProvider owns the browser flow only.
UnityAuthenticationLoginAdapter owns the chosen cloud's Unity credential exchange
and retains pending work through cancellation. Credentials are disposed after the
exchange and their string representation is redacted; disposal releases this
wrapper's reference, not a secure wipe of strings or the provider SDK's tokens.
The existing UnityPlayerAccountsSignInProvider is a compatibility composition over
these parts; new Game composition uses the neutral provider and explicit exchange.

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

## Validation boundary

Fixtures cover domain identity and result validation, provider registration, SDK authorization, explicit sign-out
between accounts, cancellation, ordering, late callbacks, cleanup and main-thread admission through controlled
providers and dispatchers. They never open a real browser, initialize Unity Services or call a remote service.
Real provider, browser and device acceptance is separate. Google, Facebook and Apple providers and a production
custom-server implementation are not included. Run the module tests to see the current count; this document does
not record one.
