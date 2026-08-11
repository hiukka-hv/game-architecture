# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- `com.unityarchitect.platforms.unity.bootstrap@0.1.0-beta.5`.
- `com.unityarchitect.threading@0.1.0-beta.1`.
- `com.unityarchitect.resource@0.1.0-beta.1`.
- `com.unityarchitect.scene@0.1.0-beta.3`.
- UniTask `2.5.11` from the pinned Git revision declared in
  `package-requirements.json`.

Resource supplies Addressables transitively. Add the pinned UniTask Git
dependency to the consuming project's `Packages/manifest.json`; Unity Architect
Package Setup validates it after import.

## Adoption

Add `PoolingModule` for the engine-independent `IObjectPool<T>` and
`IObjectPoolFactory` APIs. Generic pools support custom create, rent, return,
and destroy callbacks for any class. Their maximum size is the retained
inactive capacity; concurrent rented instances may temporarily exceed it.

Add `UnityGameObjectPoolModule` for application-owned Addressable prefab pools.
For a pool owned by a `UnitySceneServiceScope`, call
`AddSceneScopedUnityGameObjectPooling()` from its installer; the helper
registers the service and `ISceneServiceLifetime` together. Use the lower-level
`AddUnityGameObjectPooling()` only when another owner explicitly supplies
equivalent initialization and shutdown integration.

Resolve `IUnityGameObjectPoolService`, preload measured capacities behind a
valid loading visual, and rent by stable Addressable address. Prefer
`RentInactiveAsync()` when feature components must be configured before
`OnEnable`. Reset feature state before returning an instance. Do not destroy or
release a rented instance directly; its resource handle remains pool-owned.

The package does not impose an `IPoolable` component. Typed gameplay wrappers
such as projectile, enemy, popup, or effect pools should compose this service
inside the consuming feature without making the reusable package depend on
game-specific types.

## Editor tooling

Use Addressables Groups and feature-specific authoring tools for prefab
addresses. Pool configuration is code-owned and has no cross-asset authoring
surface, so this package intentionally adds no separate Editor window. Unity
Architect Package Setup remains responsible for the external UniTask check.

## Diagnostics and validation boundary

`PoolCount` and `InstanceCount` provide allocation-free ownership diagnostics;
the consuming project may expose them on an existing Resources debug page.
Compilation validates API and assembly compatibility. Validate real preloads,
cancellation, return, shutdown, memory retention, and worst-frame behavior in
Play Mode and on target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
