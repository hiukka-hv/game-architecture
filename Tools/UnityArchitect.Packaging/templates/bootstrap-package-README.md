# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- A project-level `com.cysharp.unitask` Git dependency. Bootstrap publishes its
  pinned Git requirement as `package-requirements.json`; Core Package Setup can
  detect and offer to install it after import because Unity Package Manager
  cannot declare Git dependencies transitively between packages.

## Minimal setup

1. Resolve any requirement reported by **Tools > Unity Architect > Package Setup**.
2. Add `UnityApplicationBootstrap` to one root GameObject in the initial scene.
3. Add at least one game-owned component derived from
   `UnityApplicationInstaller` under the bootstrap hierarchy.
4. Keep persistence enabled only when the bootstrap GameObject is a scene root.
5. Use **Validate Composition** in the Bootstrap Inspector before Play Mode.
6. Enter Play Mode to verify consumer initialization, startup, scene release,
   and asynchronous shutdown behavior.

Installer and module dependencies determine composition order. Hierarchy order
and Inspector component order are not dependency contracts. The bootstrap owns
the application lifetime, initializes `IUnityApplicationConsumer` components,
starts `IUnityApplicationStartConsumer` components after initialization, and
awaits application shutdown before disposal when its host is destroyed.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
