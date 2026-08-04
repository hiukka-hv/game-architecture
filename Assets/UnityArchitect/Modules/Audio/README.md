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
individual audio requests as zero-allocation. A later hot-path audio-bank API
may preload clips and provide synchronous fire-and-forget playback when real
game content proves that workflow is needed.

## Cancellation and shutdown

Every operation links caller cancellation with service shutdown. A committed
clip handle is released exactly once, SFX sources are returned exactly once,
and disposal stops music, fails pending playback tasks, drains active SFX,
releases retained handles, and destroys pooled sources.

Music operations are serialized so stop and replacement cannot race handle
ownership. Cancellation during a fade restores the previous audible level when
the current track remains active. Unity object mutation and cleanup are always
marshaled to the main thread.

## Settings, Debug, and Editor boundaries

The Game layer owns persistence of volume settings through
`AudioSettingsSynchronizer`; Audio does not depend on Save. The existing Audio
Runtime Debug page supports recurring device playback and volume checks. The
existing Audio Manager editor supports address discovery. Pool counts use
Unity's normal Inspector and do not justify another custom tool.
