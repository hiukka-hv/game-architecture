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
4. Add exactly one `IUnityApplicationStartConsumer` to the initial loaded
   composition. GameFlow's `GameFlowRunner` is the standard owner.
5. Keep persistence enabled only when the bootstrap GameObject is a scene root.
6. Use **Validate Composition** in the Bootstrap Inspector before Play Mode.
7. Enter Play Mode to verify consumer initialization, startup, scene release,
   and explicit shutdown behavior.

Installer and module dependencies determine composition order. Hierarchy order
and Inspector component order are not dependency contracts. The bootstrap
initializes `IUnityApplicationConsumer` components in the initial composition
(the bootstrap hierarchy and scenes loaded at startup; later scenes use Scene
module scopes), awaits the single startup owner, and exposes readiness plus shared shutdown through
`IUnityApplicationLifetime`. A game-owned quit or restart flow should await
`ShutdownAsync` before removing the host or quitting. `OnDestroy` invokes the
same cleanup only as a best-effort emergency fallback because Unity cannot
await that message.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
