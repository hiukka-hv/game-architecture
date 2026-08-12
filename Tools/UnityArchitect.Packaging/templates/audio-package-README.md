# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.resource@0.1.0-beta.1`.
- `com.unityarchitect.threading@0.1.0-beta.1`.
- `com.unityarchitect.lifecycle@0.1.0-beta.1`.
- Addressables `2.9.1`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

## Adoption

Place one `UnityAudioHost` in the Persistent scene. Register Domain services
with `services.AddAudioServices()`, then register the Unity adapter with
`services.AddUnityAudio(host)` after Resource, Threading, and Lifecycle are
available.

Open `Tools > Unity Architect > Audio > Audio Manager`. Create Addressables
Settings if needed, choose the shared writable Destination Group, select or
drag an `AudioClip`, accept or edit the proposed `Audio/{ClipName}` address,
and click Register / Update.
Repeated registration updates the same GUID entry and rejects duplicate
addresses owned by another asset.

For bulk adoption, keep the shared Destination Group visible, then select a
project folder and address prefix. The manager scans AudioClips recursively,
previews the effective destination and every operation, and uses relative paths
such as `Audio/UI/Click`. Existing entries default to Keep, which retains their
current group and address. The explicit alternatives move them to the
destination while retaining addresses or rebuild both address and group. The
complete batch is checked for duplicate addresses before any entry changes.
Read-only Addressables groups are never offered as destinations.

Use `[AudioAddress]` on serialized string fields to select valid audio
addresses in the Inspector. Resolve `IAudioService`, call `PlaySfxAsync` with
`SfxPlayOptions`, or call `PlayMusicAsync` with `MusicPlayOptions`. Music tasks
finish after load/replacement/fade-in; looping playback continues until replaced
or stopped. SFX tasks finish after playback and cleanup.

## Validation boundary

Editor Play Mode can validate addresses, load/release ownership, volume/mute,
cancellation, pool reuse, and cleanup after Unity destroys the scene host.
Validate audible output, simultaneous voice
count, import/load latency, compression, speaker routing, interruptions,
frame-time impact, and retained pool sizing in Development Builds on target
devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
