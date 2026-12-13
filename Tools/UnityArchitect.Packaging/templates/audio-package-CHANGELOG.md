# Changelog

## 0.1.0-beta.7

- Declare the Unity Audio module, so a project that has it disabled gets it with the package.

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Replaces the opaque UniTask commit SHA with the immutable, human-readable
  `2.5.11` release tag.
- Exports engine-independent audio services and lifecycle-safe Unity music/SFX
  playback with explicit Addressable handle ownership.
- Separates `MusicPlayOptions` and `SfxPlayOptions` so every public option has
  runtime meaning.
- Adds Audio Manager for Addressables Settings creation, clip registration,
  recursive folder scanning, one shared writable Destination Group, stable
  group selection by GUID, stable relative addresses, explained existing-entry
  policies, destination-aware previews, preflight validation, and batch
  registration.
- Keeps the Addressables Groups shortcut compact and gives the primary
  Register / Update action more visual weight than the naming helper.
- Adds `[AudioAddress]` Inspector selection with None and missing-address state.
- Makes shutdown tolerate a Unity-destroyed AudioSource while still releasing
  its Addressable handle exactly once.
- Declares Core, Resource, Threading, Lifecycle, Addressables, and pinned
  UniTask adoption requirements.
