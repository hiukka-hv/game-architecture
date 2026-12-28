# Resource Module

The Resource module provides engine-independent asset ownership contracts and
their Unity Addressables adapter.

## New project setup

The Unity adapter requires Unity Addressables and UniTask with its Addressables
integration. Create Addressables settings through Unity's Addressables Groups
window, then mark every asset consumed by this module as Addressable and assign
the stable address used by the owning feature or catalog.

Add the following modules to application composition. Module dependency
resolution determines their actual configuration order:

```csharp
builder.Modules.Add(new UnityLoggingModule(logConfig));
builder.Modules.Add(new UnityMainThreadModule());
builder.Modules.Add(new ResourceModule());
builder.Modules.Add(new UnityResourceModule());
```

Projects using the standard `CoreInfrastructureFeatureInstaller` already have
this composition. Resolve `IResourceService` for owned asset loads and
`IUnityResourceService` for owned GameObject instances. Feature-specific tools
should create and validate their own addresses; use Unity's Addressables Groups
and Analyze windows for generic Addressables authoring and diagnostics.

String fields that persist an existing Addressables key can use
`ResourceAddressAttribute`. Its property drawer filters the catalog by the
required Unity asset type, then stores the stable
address expected by `IResourceService` or `IUnityResourceService`. It never
creates or registers Addressable entries. Discovery is cached and invalidated
by project and Addressables modification events rather than repeated on repaint.

## Addresses are file names

Every Addressable asset under `Assets` is addressed by its file name without the extension: `SettingsPopup.prefab`
is `SettingsPopup`, `Menu.unity` is `Menu`, `Level12.prefab` is `Level12`. Nobody types addresses; address fields
pick from a list filtered by asset type.

- The rule runs on its own: make an asset Addressable, rename or move it, and its address follows the file name.
- Groups stay yours ([which group](../../../../Documentation/Tasks/Addressables.md)). Mark a folder Addressable in a
  group no manifest names (for example `Levels/Pack01/` in `Levels_Pack01`) and every asset saved in that folder gets its own entry in that group, under its file name.
- File names must be unique across Addressable assets. Use a type suffix (`SettingsPopup`, `GameplayHud`) and
  number repeated content without zero padding (`Level1` ... `Level1000`). When a rename gives two assets one
  address, the rule logs a warning naming both.
- An asset or folder with the label `manual-address` keeps the address set by hand: entries that only let bundles
  share an asset, which nobody loads by address.
- When the rule changes an address it also updates assets, prefabs and scenes that stored the old one. Addresses
  written as code constants are not changed; keep defaults in code empty or equal to the file name.
- **Project Settings > Unity Architect > Address Naming** switches the rule and the manual label.
- `AddressNamingTests` fails when an address drifts from its file name or two assets share one.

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

```csharp
if (!await resources.ExistsAsync<AudioClip>(address, token))
{
    throw new InvalidOperationException($"Address '{address}' is not an AudioClip entry.");
}

using (IResourceHandle<AudioClip> clip = await resources.LoadAsync<AudioClip>(address, token))
{
    Play(clip.Value);
}

IUnityResourceInstanceHandle popup = await unityResources.InstantiateHandleAsync(popupAddress, parent, false, token);
// ... later, at the ownership boundary:
popup.Release();
```

`ExistsAsync<T>(key)` checks that the key resolves to an asset of that type without loading it, so a feature can
validate its addresses at startup and report a clear message.

## Releasing memory

Releasing handles is the primary way memory returns. Addressables unloads an
AssetBundle, and every asset it holds, only when nothing in that bundle is
still referenced. A released asset in a bundle that stays open (for example a
route scene's assets while the Persistent scene shares their bundle) remains in
memory until the bundle unloads or Unity unloads unused assets. Group layout
therefore matters: keep content with different lifetimes in different bundles.

- `IUnityAssetMemory.UnloadUnusedAssetsAsync()` asks Unity to unload
  unreferenced assets. Call it only while the screen is covered, because it can
  take a noticeable frame. The Game route navigator calls it in the covered
  cleanup stage after releasing an exited route.
- `UnityLowMemoryAssetUnloader` does the same on the operating system's
  low-memory warning, at most once every 30 seconds, as a last resort.

Neither replaces releasing handles. Unity documents that this unload is not
tracked by Addressables, and an asset still referenced through an Addressables
handle is not unloaded.

## Cancellation and threading

Starting an Addressables operation does not make the underlying provider
cancelable. Cancellation stops waiting on the next Unity PlayerLoop update and
releases the operation handle. Addressables may finish internal provider work
before completing that release.

Addressables operations start on the Unity main thread. Releasing a handle from
another thread posts the release to the configured main-thread dispatcher.
That off-thread `Release()` call transfers cleanup ownership to the queue; it
does not wait for the underlying Addressables release to finish. Required
shutdown cleanup must run on the main thread or finish before the dispatcher is
disposed.

## Diagnostics

`IUnityResourceDiagnostics` reports active asset handles and active instances
created through the Unity adapter. The counters are intended for leak checks in
Development Builds and do not retain references to loaded objects.

The adapter does not globally reclaim consumer-owned resources at application
shutdown. Each consumer remains responsible for releasing its handles during
its own shutdown, cancellation, or scene cleanup path.

## Editor selection freshness

The resource picker uses the field's declared asset type.
Before applying a selection, it refreshes Addressables membership and checks
that the address still identifies the same unique asset and that every selected
owner is unchanged. If a source asset or target changes while the picker is
open, no value is written; reopen the picker to select from current data.
Successful multi-object changes participate in Undo.
