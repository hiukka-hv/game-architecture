# Pooling Module

The Pooling module contains two independent layers:

- `UnityArchitect.Systems.Pooling` provides the engine-independent
  `IObjectPool<T>` and `IObjectPoolFactory` contracts.
- `UnityArchitect.Platforms.Unity.Pooling` provides an Addressables-backed
  GameObject pool for Unity projects.

## GameObject ownership

`IUnityGameObjectPoolService` owns every GameObject it creates. Callers borrow
an instance through `RentAsync()` and must return the same instance through
`ReturnAsync()`. Callers must not destroy or release rented instances directly.

Internally each pooled object retains its `IUnityResourceInstanceHandle`.
Clearing or shutting down the pool releases the handle, which destroys the
instance and releases its Addressables operation exactly once. If borrowed game
code destroys an instance accidentally, returning it still releases the owned
handle and removes the broken entry.

## Loading and frame behavior

Addressables creation is serialized by a creation gate. This prevents multiple
pool keys from producing an uncontrolled instantiation burst and associated
asset upload or layout spike. Pool state has a separate gate, so returning an
instance or renting an already inactive instance does not wait for a slow asset
load.

Preload intentionally creates objects sequentially. Run large preloads behind
a valid loading visual and choose counts from target-device measurements. The
module performs no polling or per-frame work.

`maximumRetained` limits inactive instances retained by one key; it does not
limit the number of instances that may be rented concurrently. Every operation
for a key must use the same value until that pool is cleared.

## Lifecycle

The service supports either application composition through
`UnityGameObjectPoolModule` or scene composition through
`AddUnityGameObjectPooling()`. Do not install both scopes for the same owner.

Application and scene shutdown stop new operations, wait for the current
creation, remove all ownership state, and await every Addressables handle
release on the Unity main thread before reporting completion. `Dispose()` is
an idempotent fallback and expects asynchronous shutdown or other operations
to have completed first.

A zero-count preload is a no-op. Failed or cancelled creation does not retain
an empty bucket, while instances committed by an earlier preload iteration
remain owned and available. This makes partial preload progress explicit
without allowing invalid keys or cancelled requests to grow the pool registry.

## Diagnostics and performance boundaries

Runtime Debug exposes only read-only pool and instance counts on the existing
Resources page. Creating, renting, returning, and clearing pooled objects are
application workflows rather than permanent Debug controls.

The service performs no polling or per-frame work. This does not prove that an
individual async call is allocation-free: task continuations, Addressables,
and first-time collection growth can allocate. Preload behind a valid loading
visual, warm the intended capacity, and verify operation allocations and
worst-frame time on a target device before claiming a zero-GC hot path.
