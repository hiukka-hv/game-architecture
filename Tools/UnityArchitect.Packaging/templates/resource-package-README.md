# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.threading@0.1.0-beta.1`.
- `com.unity.addressables@2.9.1`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

Unity Package Manager resolves Addressables from the Registry. Add the pinned
UniTask Git dependency to the consuming project's `Packages/manifest.json`;
Unity Architect Package Setup validates both requirements after import.

## Adoption

Create Addressables settings with Unity's Addressables Groups window, then mark
each consumed asset Addressable and assign the stable address owned by its
feature or catalog. Add `ResourceModule` and `UnityResourceModule` after
Logging and Threading in application module composition.

Resolve `IResourceService` for owned asset loads and
`IUnityResourceService` for owned GameObject instances. Retain every returned
handle for exactly as long as its resource is used, then call `Release` or
`Dispose` at the ownership boundary. Do not destroy instances owned by an
`IUnityResourceInstanceHandle` directly.

Cancellation stops awaiting an Addressables operation and releases its handle;
the underlying provider may still finish internal work. Off-thread release
transfers cleanup to the main-thread dispatcher. Required shutdown cleanup must
finish before the dispatcher is disposed.

`IUnityResourceDiagnostics` reports active asset and instance counts without
retaining loaded objects. The adapter does not globally reclaim consumer-owned
handles during application shutdown.

## Editor tooling

Use Unity Addressables Groups and Analyze for generic authoring and diagnostics.
Feature-specific tools should create and validate their own addresses, so this
package intentionally adds no competing Resource Editor window.

## Validation boundary

Compilation validates API and assembly compatibility. Validate real provider
loads, cancellation, handle release, memory behavior, and device frame impact
in Play Mode and on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
