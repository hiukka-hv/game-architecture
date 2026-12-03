# Pooling Module

The Pooling module contains two independent layers:

- `UnityArchitect.Systems.Pooling` provides the engine-independent
  `IObjectPool<T>` and `IObjectPoolFactory` contracts.
- `UnityArchitect.Platforms.Unity.Pooling` provides an Addressables-backed
  GameObject pool for Unity projects.

## Adoption

Add `PoolingModule` when only the engine-independent `IObjectPool<T>` factory is
needed. Application composition that needs Addressable prefab pooling should
add `UnityGameObjectPoolModule`; its declared module dependencies install the
Resource and main-thread services before the pool.

For a scene-owned pool, call `AddSceneScopedUnityGameObjectPooling()` from a
`UnitySceneServiceInstaller`. The helper registers both the pool service and its
`ISceneServiceLifetime`, so scene initialization and asynchronous cleanup cannot
be omitted accidentally. `AddUnityGameObjectPooling()` remains the lower-level
registration for a custom owner that supplies its own lifecycle integration.

The package root declares pinned UniTask through `package-requirements.json`.
Addressables is supplied transitively by the Resource package. Unity Architect
Package Setup reports a missing UniTask requirement after import and otherwise
shows the module as ready.

Generic pools accept custom create, rent, return, and destroy callbacks for any
class. Unity prefab behavior stays feature-owned: rent a GameObject inactive,
configure its components, then activate it. Reset feature state before return.
The package intentionally does not require every prefab to implement a shared
pool lifecycle interface.

## GameObject ownership

`IUnityGameObjectPoolService` owns every GameObject it creates. Callers borrow
an instance through `RentAsync()` and must return the same instance through
`ReturnAsync()`. Callers must not destroy or release rented instances directly.

Use `RentInactiveAsync()` when transform, data, or presentation state must be
configured before `OnEnable` and rendering. The returned object is already
owned by the caller but remains inactive until the caller explicitly activates
it.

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

After preloading, main-thread gameplay code can use `TryRent()` and
`TryReturn()` for a synchronous fast path. These methods never instantiate or
wait. `TryRent()` returns false when no inactive instance is available or pool
state is busy. `TryReturn()` returns false while state is busy and leaves
ownership with the caller, which can retry or use `ReturnAsync()`. Passing
`activateOnRent: false` allows configuration before activation.

`maximumRetained` limits inactive instances retained by one key; it does not
limit the number of instances that may be rented concurrently. Every operation
for a key must use the same value until that pool is cleared.

## Lifecycle

The service supports either application composition through
`UnityGameObjectPoolModule` or scene composition through
`AddSceneScopedUnityGameObjectPooling()`. Do not install both scopes for the
same owner.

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

The service performs no polling or per-frame work. The successful warmed
`TryRent()` and `TryReturn()` paths do not create tasks or start Addressables
operations. Unity callbacks triggered by parenting or activation remain outside
the module's allocation guarantee. Async calls, Addressables, and first-time
collection growth can allocate. Preload behind a valid loading visual, warm the
intended capacity, and verify operation allocations and worst-frame time on a
target device before claiming a zero-GC gameplay path.

Default retention values are owned by `IObjectPoolFactory.DefaultMaximumSize`
(100) and `IUnityGameObjectPoolService.DefaultMaximumRetained` (32). Interface
and implementation optional parameters use these same constants. Callers can
override capacity; these defaults are not concurrent-rental limits.

## Examples

```csharp
// Engine-independent pool.
IObjectPool<StringBuilder> builders = poolFactory.Create(
    create: () => new StringBuilder(256),
    onReturn: builder => builder.Clear(),
    maximumSize: 16);
StringBuilder item = builders.Rent();
try { item.Append("text"); }
finally { builders.Return(item); }

// Addressable GameObjects: configure while inactive, then activate.
GameObject bullet = await pool.RentInactiveAsync("Bullets/Basic", parent, cancellationToken: ct);
bullet.transform.SetPositionAndRotation(position, rotation);
bullet.SetActive(true);
// ...later, by the same owner:
await pool.ReturnAsync(bullet, ct);

// Preload behind a loading visual, then use the synchronous fast path.
await pool.PreloadAsync("Bullets/Basic", 16, cancellationToken: ct);
if (pool.TryRent("Bullets/Basic", out GameObject fast)) { /* ... */ }
```

When `ILogService` is registered, low-memory release failures go through it
(source `Pooling`); otherwise they go to the Unity console.
