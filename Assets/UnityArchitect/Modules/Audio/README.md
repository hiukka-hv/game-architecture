# Audio

The Audio module keeps game-facing contracts engine-independent while the Unity
adapter owns `AudioSource`, `AudioClip`, frame updates, and resource handles.
The project composes the adapter from the Persistent scene because audio must
survive normal scene navigation.

## Quick start

Register the domain service and the Unity adapter, then play through `IAudioService`:

```csharp
services.AddAudioServices().AddUnityAudio(host);   // host: the scene-owned UnityAudioHost

await audio.PlayMusicAsync(musicAddress, new MusicPlayOptions(volume: 0.8f, fadeDuration: 0.5f), token);
await audio.PlaySfxAsync(clickAddress, new SfxPlayOptions(0.8f), token);
// 4 semitones up; pitch 2 is an octave up and twice as fast
await audio.PlaySfxAsync(chimeAddress, new SfxPlayOptions(pitch: Mathf.Pow(2f, 4 / 12f)), token);
audio.SetVolume(AudioChannel.Music, 0.5f);
audio.SetMuted(AudioChannel.Sfx, true);

using (suspension.AcquireSuspension())   // IAudioSuspension: silences everything, for example during a full-screen ad
{
    await ShowAdAsync();
}
```

`CurrentMusicKey` is the key of the music that is playing, or null. A track asked for with `PlayMusicAsync` is
named only once it has loaded and started. Music calls run in order, so `StopMusicAsync(fade)` stops whatever is
playing when its turn comes, including a track the next screen asked for just before. To stop only your own track,
call `StopMusicAsync(key, fade)`: it stops only if that key is still the track when the stop runs.

```csharp
await audio.StopMusicAsync("MusicLevel", 0.3f);   // the menu's track, asked for meanwhile, keeps playing
```

Do not decide a stop by reading `CurrentMusicKey` first: between the check and the stop, another track may already
be loading. Playing the key that is already playing keeps the track and only updates its volume and loop; the fade
duration is ignored. Volume and
mute settings are held in memory by the backend. Persisting them is the application's job (in this repository,
the Settings feature saves them and reapplies them at startup).

## Why the Unity host exists

`UnityAudioHost` is the scene-owned anchor for Unity audio objects. It creates
the music source and reusable SFX sources; the installer only validates and
registers that host. Keep the host in the same Persistent scene as
`AudioServiceInstaller` and do not move Unity object ownership into the domain
service.

Host initialization publishes its music source only after successful creation
and configuration; failure destroys only the newly created component. Repeated
initialization keeps the original source. If the owned music component is
destroyed externally, access and reinitialization fail rather than silently
replacing a source held by an existing player.

SFX creation registers ownership only after configuration succeeds and rolls
back the new child on failure. The host records each owned child independently
of its AudioSource component so destroyed components cannot leave orphan
children during later create or destroy operations. DestroySfxSource ignores
foreign sources and the music source. Owned children are deactivated before
destruction, with immediate destruction in Edit Mode and deferred destruction
during play. Diagnostics count only live sources without mutating ownership.
These Unity object operations require the main thread. Host ownership is covered by `AudioHostTests`.

## Composition and registration ownership

AddAudioServices and AddUnityAudio register the domain service, scene-owned
host and backend aliases without creating AudioSource objects. The first
backend resolution initializes the host on the Unity main thread after
dependency checks, then constructs the players and subscribes to lifecycle
updates. Invalid host configuration is rejected at initialization; callers
that require the music source before backend resolution must explicitly
initialize the host. Registration failures do not initialize a fresh host.
The Core collection does not provide transactional multi-service registration;
discard a partially registered collection if registration fails.

IAudioBackend, IAudioSfxBank and IAudioSuspension resolve the same singleton
backend within one scope. The DI resolver tracks its disposable identity once;
scope disposal cleans up backend-owned players and subscriptions, not the
scene-owned host. Failed backend resolution does not publish a backend;
an already initialized host keeps its scene-owned music source for a later
resolution attempt. One active backend per host is the supported composition.

The Game Persistent scene resolves the audio settings synchronizer and UI
audio preloader while building scene lifetimes, before shared scope
publication. This keeps initialization and SFX prewarming in the startup
loading flow rather than deferring them to the first playback request.
Composition is covered by the Game startup tests.

## Audio authoring safety

The Audio Manager validates the destination, direct asset identity, exact
address ownership and writable source before mutation. Newly entered addresses
retain the existing trim rule; catalog discovery never trims existing keys.
The catalog includes direct AudioClip entries and reports collisions with
other direct Addressables entries, including non-audio assets. An address
owned only by non-audio assets remains missing in the audio selector. Implicit
folder-derived keys and labels are not an exhaustive runtime catalog check.

Folder preview validates policies and indexes direct address ownership once
per preview. Keep does not mutate existing entries; move and rebuild require
a writable source. Registration records settings and all affected groups in
one Undo group, saves affected assets, and attempts Undo recovery on failure.
This is not an atomic AssetDatabase transaction; rollback failures are
reported alongside the original failure.

Public catalog reads return defensive array copies. Inspector snapshots
remain cached and refresh on project changes, Addressables modifications and
Undo/Redo. Picker selection revalidates the unique live owner and serialized
target snapshot before writing; clearing a value does not require discovery.
Manager and picker share search semantics and skip destroyed clip references.
Authoring tests use temporary settings and assets.

## Public playback API

Music and SFX use separate options so every exposed field has runtime meaning:

```csharp
await audio.PlayMusicAsync(
    musicAddress,
    new MusicPlayOptions(0.8f, 0.5f, true),
    cancellationToken);

await audio.PlaySfxAsync(
    clickAddress,
    new SfxPlayOptions(0.8f),
    cancellationToken);
```

The domain service validates arguments synchronously before forwarding to the
backend. Audio keys must be nonblank and are forwarded unchanged. Volume must
be finite and within [0, 1]; fade duration must be finite and nonnegative.
The service and immutable playback options share the same validation rules.
Null options select cached defaults: unit volume, zero music fade and looping
music. Unsupported channels are rejected before volume validation. Valid
requests forward the caller's cancellation token and return the original
backend task without wrapping errors. Platform adapters retain their own
boundary checks and own playback state, resource lifetime and cancellation.
The Unity backend synchronizes volume and mute state with shutdown admission.
Getters return committed logical settings, not native AudioSource values.
Each effective-volume calculation reads master and channel settings under
one lock and preserves playback base volume and music fade factor.
Main-thread setters apply pending changes synchronously; worker-thread
setters post application to the main thread without holding the state lock.
A rejected post throws while leaving the logical setting and any unapplied
update pending. Repeating even an unchanged setting can retry a pending
update. An application failure also retains pending state while the backend
is live; independent music and SFX application attempts are preserved.
A callback claims the pending update before applying it, so a concurrent
setter can leave another update pending. Redundant callbacks do nothing
when no update remains. Source updates are not atomic across all players.
Shutdown clears pending volume updates and rejects new settings operations;
queued callbacks arriving after shutdown do nothing.
This contract requires a live dispatcher for worker-thread updates and does
not imply that every backend operation is thread-safe. No automatic retry
loop is introduced. Volume and mute are covered by `AudioBackendLifecycleTests`.

Domain regression tests exercise the public contract through a fake backend
and the existing DI scope.

Use `[AudioAddress]` on serialized string fields. The package drawer selects
only Addressable `AudioClip` entries, retains a missing value for repair, and
offers `None`; game scripts do not need to type addresses by hand. Its picker
searches case-insensitively by address, Addressables group, clip name, or asset
path. Catalog discovery is event-driven and cached, so Inspector layout and
repaint consume a snapshot instead of scanning Addressables. Selecting an
address supports multi-object editing and Unity Undo.

## SFX source pool

The host prewarms SFX sources when Persistent services initialize, while the
loading screen still owns the visible frame. `Prewarmed Sfx Sources` should
cover normal concurrent playback on the target device. Sources above that count
are created only when a larger burst occurs.

Returned sources are retained up to `Retained Sfx Sources`; excess burst
sources are destroyed after playback so an unusual peak does not permanently
grow the scene. The retained count must be greater than or equal to the
prewarmed count. Tune both values from Development Build measurements rather
than assuming the defaults fit every game.

The pool uses last-in-first-out reuse and removes destroyed idle entries before
evaluating retention capacity. A source remains locally owned until prewarm or
return commits it to the idle collection, or rent transfers it to playback.
Reset or activation failure attempts destruction instead of reusing a damaged
source. Destroyed component references are forwarded to the host to remove
orphan child objects. Disposal attempts every idle entry independently and
reports aggregated failures; individual destruction attempts are not retried by
the pool. The host remains the Unity object owner, and native destruction
failure may still require host-level recovery. Pool operations run on the
main thread. Lifecycle and capacity are covered by `AudioSourcePoolTests`.

Host creation and pool return share the default AudioSource configuration:
enabled, playOnAwake disabled, listener pause respected, two-dimensional
playback, unit volume and unit pitch. Return stops playback, detaches its clip,
clears loop, restores these defaults and resets local position before retention.
A reused source receives its new clip and effective volume at playback commit.
The contract covers the module's own source configuration; arbitrary external
mutation of idle sources, added components or mixer settings is not supported.
Reset and reuse are covered by `AudioSourcePoolTests`.

## Frame and allocation behavior

Music fades and active SFX are advanced by one shared Unity lifecycle callback.
There is no task or dispatcher polling loop per playback. The unchanged-frame
update path is designed to avoid managed allocations; allocation and frame-time
behavior have not been measured by profiling. Source creation and destruction
are avoided during normal playback when the pool is sized correctly.

`PlayMusicAsync`, `StopMusicAsync`, and `PlaySfxAsync` still allocate operation
state because they load resources and expose `Task` completion. Do not describe
individual audio requests as zero-allocation.

## Resident SFX bank

`IAudioSfxBank` keeps a clip loaded until it is released, so frequent sounds
such as UI clicks do not load and release their clip (and possibly its bundle)
on every press. `PlaySfxAsync` borrows a resident clip when one exists and
otherwise loads on demand. Each borrow retains a playback lease, including the
interval between borrowing and playback commit. Preload is idempotent for an
already resident key, not reference counted per caller. The owner that preloads
a key releases it; the Game does this for UI feedback sounds for the Persistent
scene's lifetime.

Releasing a resident key removes it from the bank when the dispatched release
runs. Existing leases remain valid until playback cleanup; the underlying
resource is released once bank ownership and every lease have ended. Preloading
the same key again creates an independent entry without invalidating old
leases. Disposing the bank drops ownership of all remaining entries. Ownership
mutation stays on the main thread. Pending playback cleanup requires a live
dispatcher; shutdown ordering remains a separate lifecycle concern. Resident
clips are intentionally kept on `LowMemory` to avoid per-press load churn.

Preload links caller cancellation with backend shutdown. Resident lookup and
commit validate disposal and cancellation on the main thread. An uncommitted
handle remains owned by the preload operation and is released on the main
thread even if loading completes after cancellation. Concurrent preloads of
the same key retain one entry and release redundant handles. A successful
commit transfers ownership to the bank, so cancellation after commit does not
remove that entry. Operation and cleanup failures are reported together.
Release of a pending handle still requires a functioning dispatcher.

Resident ownership and preload regression tests use controlled loads and
commits with fake handles.

## Suspension

`IAudioSuspension.AcquireSuspension()` pauses all game audio through
`AudioListener.pause` until the last handle is disposed. Handles are counted, so
overlapping handles of the same backend are safe. The Game's full-screen ad
guard holds one while an interstitial or rewarded ad owns the screen. Acquire
on the main thread; prefer releasing there as well. An off-thread final release
posts restoration to the dispatcher. Until restoration runs, the backend still
owns the captured listener pause state. A new acquisition before that callback
runs retains the original state and prevents premature restoration.

The last release restores the pause state captured on the first acquisition.
Backend disposal invalidates outstanding handles and restores that state during
main-thread cleanup, even if a resume was already queued. Late handles and
queued resumes cannot mutate a disposed backend's suspension state. This assumes
a single active audio backend and no competing writes to the global listener
pause flag; cross-backend lifecycle ordering and dispatcher rejection remain
integration concerns.

SFX completion checks the actual listener pause flag, including the interval
before a queued resume runs. An active, enabled source with a clip that obeys
listener pause retains its playback lease while the listener is paused, even
if `isPlaying` is false. Cancellation, destroyed or disabled sources, cleared
clips and disposal still trigger cleanup. Sources configured to ignore listener
pause use their normal playback completion check. A stopped source that still
has its clip and obeys listener pause may be retained until resume; this avoids
premature completion when a paused source cannot be distinguished from a
stopped source. The host owns its sources; external source mutation is not a
supported playback control API.

Music suspension pauses audible playback, not Play/Stop operation processing.
A committed track retains its resource while the listener is paused. New tracks
can be committed in suspension, and replacement or stop can release the old
track without waiting for listener resume. Fade-out eligibility requires an
owned handle and an active, enabled source with a clip; a source that obeys
listener pause remains eligible even when its `isPlaying` flag is false.
A stopped or invalid source outside that condition is not faded.

Music fades continue using unscaled lifecycle time during listener suspension.
When lifecycle updates themselves stop (for example, while an application is
backgrounded), a nonzero-duration fade waits for updates or cancellation.
Cancellation and disposal retain their normal cleanup contracts; no background
timer is introduced. On resume, the currently owned track plays at its current
fade-adjusted volume. Sources that ignore listener pause follow normal playback
eligibility.

Suspension is covered by `AudioSuspensionTests`.
Actual audio behavior on target devices and completion tests requiring positive
Unity frame time remain runtime verification items.

## Cancellation and shutdown

Playback operations link caller cancellation with service shutdown. SFX
cleanup first returns the source (stop, clear the clip, reset), then releases
the owned handle or resident lease. Partial commits use the same ordering.
Cleanup is idempotent; if a cleanup step fails, the remaining step is still
attempted. Operation and cleanup failures are preserved together, and a failure
recorded by the lifecycle callback is also observed by the awaiting playback.
Completed cleanup does not require another dispatcher invocation. Source reset
failure recovery and dispatcher availability remain separate integration
concerns.

Backend construction requires the Unity main thread and a valid music source.
Initialization owns the shutdown token and each successfully constructed player
until lifecycle registration succeeds. Failure rolls back attempted lifecycle
registration and acquired resources in reverse order; rollback errors are
reported together with the initialization failure. Host-owned sources remain
owned by the host. Partial source creation inside the pool is a separate
ownership boundary.

Music and SFX update callbacks, including volume application, are attempted
independently. A failure in one does not skip the other; multiple failures
are aggregated and a single failure retains its original exception. Normal
updates do not allocate an exception collection or per-frame delegates.

Shutdown rejects new operations before canceling in-flight work. Linked token
creation is synchronized with shutdown initiation, and cancellation callbacks
run outside the lifecycle lock. Cancellation callback failures do not prevent
cleanup. Main-thread cleanup independently attempts lifecycle unsubscription,
music disposal, SFX disposal, restoration of the captured listener pause and
shutdown token source disposal, in that order. The attempt is guarded against
duplicate or reentrant execution; individual failed releases are not retried.
Synchronous failures are aggregated and reported; failures in posted cleanup
are reported through the dispatcher.

Worker-thread disposal queues main-thread cleanup without waiting for it.
If dispatch is rejected, shutdown remains requested but the cleanup attempt
has not started. A later Dispose on the main thread can perform cleanup, even
if an earlier request is still queued. The queued callback then does nothing.
The owning integration must keep the dispatcher and resource dependencies
available until all pending operations finish their cleanup; backend Dispose
does not join outstanding tasks or guarantee recovery after dispatcher shutdown.

SFX cleanup and backend lifecycle regression tests exercise ownership and
injected failures without waiting for clip duration.

Music operations are serialized so stop and replacement cannot race handle
ownership. Every acquired operation gate is released in a finally block, even
if rollback fails. A newly loaded handle remains local until the main-thread
commit transfers ownership before configuring the source. Failed commits and
fade-ins roll back only their own handle. Cleanup clears the owned handle
before attempting source detachment and resource release, preventing a second
release after a cleanup exception. If rollback fails, both the operation and
cleanup exceptions are reported. Resource release is still attempted if source
cleanup fails; recovery after dispatcher rejection or source mutation failure
remains a separate lifecycle concern. Music ownership is covered by `AudioMusicPlayerTests`.

Fade initialization and cleanup share one protected operation boundary.
A fade is attached only after initial volume application succeeds. Completion,
cancellation, failure and disposal detach only that operation; the update
callback reports fade faults to its task instead of leaving it pending.
Cancellation completes the fade task without mutating Unity objects on a
worker thread. A failed fade-in rolls back the new track; a failed or canceled
fade-out restores the previous fade factor if the same track is still owned
and its source remains valid. Stop checks cancellation at its main-thread
release boundary; a completed release is not rolled back. If restoration
fails, both errors are reported. Completed fades do not require an additional
detach dispatch.

A destroyed music source faults an active fade, allowing the owner to clean
up the resource; without an active fade, the next update releases the owned
handle. Volume updates skip destroyed sources. Unity object mutation and
cleanup are marshaled to the main thread. Cleanup failures outside an active
operation may still propagate from the lifecycle callback. Dispatcher shutdown
ordering remains a separate concern.

Tests requiring positive Unity frame time or active audio playback must be
verified in the appropriate Editor or Play Mode environment.

## Settings, Debug, and Editor boundaries

The Game layer owns persistence of volume settings through
`AudioSettingsSynchronizer`; Audio does not depend on Save. The existing Audio
Runtime Debug page supports recurring device playback and volume checks. The
package Audio Manager creates missing Addressables Settings and exposes one
shared, writable `Destination Group` for both single-clip and folder workflows.
The selection survives group refreshes by GUID and falls back to the default
Addressables group when needed. The manager accepts an `AudioClip` by object
selection or drag-and-drop, proposes an `Audio/{ClipName}` address, and
registers or updates the entry idempotently. It can also scan a folder
recursively and preview the effective destination plus register, move, rebuild,
and keep counts before one batch operation. Folder addresses preserve relative
paths, and existing entries default to Keep so batch adoption cannot silently
break serialized addresses or move existing entries; explicit policies explain
when entries move or rebuild their addresses.
`UnityAudioHost` keeps Unity's normal Inspector for its two bounded pool counts
and adds only a shortcut to Audio Manager.

## Address picker freshness

The Audio Address picker checks current Addressables entries before committing a
selection. The address must still identify exactly one live AudioClip and that
clip must match the original option. Rename, removal, duplication or remapping to
a different clip rejects the stale selection. Changed or destroyed serialized
targets also reject the entire write, including a clear operation. Reopen the
picker after rejection; accepted selections preserve multi-object Undo. This
check does not change persisted address strings or runtime resource ownership.

## Dependency and verification notes

The Systems assembly references Core only and has no Unity engine dependency.
Unity playback uses Resource, Threading and Lifecycle contracts; Editor authoring
uses Addressables Editor and shared EditorUi. Keep the declared Addressables
and UniTask package requirements for compatible Resource/Threading installation.
Validation at both the domain and adapter entry points is intentional: backend
contracts can also be resolved directly. No public API or serialized asset
migration is needed. Regression tests are authored, not executed; compile,
Test Runner, device behavior and profiling remain separate verification gates.
