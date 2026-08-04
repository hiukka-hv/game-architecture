# Resource Module

The Resource module provides engine-independent asset ownership contracts and
their Unity Addressables adapter.

## Ownership

- Load assets through `IResourceService.LoadAsync<T>()` and retain the returned
  `IResourceHandle<T>` for exactly as long as the asset is used.
- Instantiate new Unity objects through
  `IUnityResourceService.InstantiateHandleAsync()` and retain the returned
  `IUnityResourceInstanceHandle`.
- Call `Release()` or `Dispose()` exactly once at the ownership boundary. Both
  handle implementations are idempotent, so repeated cleanup paths are safe.
- Do not call `Object.Destroy` for an instance owned by a resource instance
  handle. Releasing the handle destroys the object through Addressables.

`InstantiateAsync()` and `ReleaseInstance()` remain available for migrating
older consumers. New code should use the owned handle API so an instance cannot
be separated from the operation that must release it.

## Cancellation and threading

Starting an Addressables operation does not make the underlying provider
cancelable. Cancellation stops waiting on the next Unity PlayerLoop update and
releases the operation handle. Addressables may finish internal provider work
before completing that release.

Addressables operations start on the Unity main thread. Releasing a handle from
another thread posts the release to the configured main-thread dispatcher.

## Diagnostics

`IUnityResourceDiagnostics` reports active asset handles and active instances
created through the Unity adapter. The counters are intended for leak checks in
Development Builds and do not retain references to loaded objects.

The adapter does not globally reclaim consumer-owned resources at application
shutdown. Each consumer remains responsible for releasing its handles during
its own shutdown, cancellation, or scene cleanup path.
