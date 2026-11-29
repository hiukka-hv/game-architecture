# Audio

The Audio module keeps game-facing contracts engine-independent while the Unity
adapter owns `AudioSource`, `AudioClip`, frame updates, and resource handles.
The project composes the adapter from the Persistent scene because audio must
survive normal scene navigation.

## Why the Unity host exists

`UnityAudioHost` is the scene-owned anchor for Unity audio objects. It creates
the music source and reusable SFX sources; the installer only validates and
registers that host. Keep the host in the same Persistent scene as
`AudioServiceInstaller` and do not move Unity object ownership into the domain
service.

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

## Frame and allocation behavior

Music fades and active SFX are advanced by one shared Unity lifecycle callback.
There is no task or dispatcher polling loop per playback and unchanged frames
do not allocate managed memory in the Audio update path. Source creation and
destruction stay out of normal playback when the pool is sized correctly.

`PlayMusicAsync`, `StopMusicAsync`, and `PlaySfxAsync` still allocate operation
state because they load resources and expose `Task` completion. Do not describe
individual audio requests as zero-allocation.

## Resident SFX bank

`IAudioSfxBank` keeps a clip loaded until it is released, so frequent sounds
such as UI clicks do not load and release their clip (and possibly its bundle)
on every press. `PlaySfxAsync` borrows a resident clip when one exists and
otherwise loads on demand. The owner that preloads a key releases it; the Game
does this for UI feedback sounds for the Persistent scene's lifetime. Resident
clips are intentionally kept on `LowMemory`: they are small, and dropping them
would bring back the per-press load the bank exists to avoid.

## Suspension

`IAudioSuspension.AcquireSuspension()` pauses all game audio through
`AudioListener.pause` until the last handle is disposed. Handles are counted, so
overlapping owners are safe. The Game's full-screen ad guard holds one while an
interstitial or rewarded ad owns the screen. Acquire and release on the main
thread.

## Cancellation and shutdown

Every operation links caller cancellation with service shutdown. A committed
clip handle is released exactly once, SFX sources are returned exactly once,
and disposal stops music, fails pending playback tasks, drains active SFX,
releases retained handles, and destroys pooled sources.

Music operations are serialized so stop and replacement cannot race handle
ownership. Cancellation during a fade restores the previous audible level when
the current track remains active. Unity object mutation and cleanup are always
marshaled to the main thread. Shutdown also treats a Unity-destroyed audio host
as an expected lifecycle path: it skips invalid Unity object mutation while
still releasing every owned Addressable handle exactly once.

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
