# Scene

Scene provides an engine-independent scene registry and orchestration service,
plus a Unity Addressables adapter that owns additive load handles, scene roots,
scene-scoped services, and scoped content lifecycles.

## Runtime sequence

A scene request can stop after the Addressable scene is loaded, or continue
through these explicit stages:

1. activate Unity scene content;
2. find and initialize the single `ISceneRoot`;
3. optionally make the scene Unity's active scene;
4. enter its lifecycle participants;
5. exit, shut down scoped services, and unload in reverse ownership order.

Loading without content activation is useful for preloading behind a valid
visual owner. Unity objects, scene activation, root discovery, and active-scene
changes stay on the Unity main thread. Cancellation is honored before ownership
commits; cleanup and rollback continue without caller cancellation once a
resource must be released.

Each `LoadAsync` call may clean up only the operation it created and registered.
A failed or canceled request against an already loaded scene leaves that
existing scene owned by `SceneService`. Failed shutdown can be retried, and the
service refuses disposal while any scene operation remains registered.
If a newly owned operation fails and its cleanup also fails, the request reports
both exceptions and retains the operation so a later unload can retry cleanup.
When Unity has already destroyed a scene, as on Play Mode exit or quit, unload
marks it unloaded without error; Addressables releases its load handle with
that scene unload.

## Scene state and events

`ISceneService.GetState(id)` returns one `SceneState` per scene: `Unloaded`,
`Loaded`, `ContentActivated`, `Initialized` or `Entered`; each state includes the
ones before it. The `IsLoaded`, `IsContentActivated`, `IsInitialized` and
`IsEntered` queries answer the same question one step at a time.
`ActiveSceneId` is the scene made active through the service, and
`LoadedSceneIds` lists loaded scenes in load order.

`SceneStateChanged` (id, previous, current) and `ActiveSceneChanged` are raised
after an operation finishes and releases its turn, outside the service's locks,
so a handler may read the service. Each transition is reported once, in order;
a load that fails and is cleaned up reports nothing for that scene. A failing
handler is reported through `SafeEventInvoker` and does not stop the others.
Handlers run on the thread that finished the operation (the Unity main thread
for Unity scenes). Use the events for loading UIs, analytics, or releasing
unused assets after a scene unloads; there is no need to poll each scene.

`ActivateContentAsync` is the single activation step of `PrepareAsync`; use
`PrepareAsync` when the root must also be initialized.

## Scene roots and services

Every managed scene contains exactly one `UnitySceneRoot`. It owns configured
Core `IScopeLifecycleParticipant` components and an optional
`UnitySceneServiceScope`. Installer order comes from declared module
dependencies, not hierarchy or Inspector component order. `ViewRoot`
implements the participant contract when MVP is installed, but Scene does not
depend on MVP and other presentation roots may implement the same contract.

- `UnityLocalSceneServiceScope` exposes services only inside its scene.
- `UnitySharedSceneServiceScope` publishes services for scenes initialized
  afterward; the most recently published shared provider has precedence.
- scenes without a scope resolve directly from existing shared and application
  services.

Before installers validate, the scope calls each installer's
`PrepareConfiguration(parentProvider)`. An installer overrides it to swap a
serialized config for one the parent scope supplies; the default does nothing.

### Content chosen by config

A package scene can show content that the game picks: put a subclass of `UnitySceneContentMount` under the scene
root and return the prefab from `SelectPrefab(applicationServices)`, usually from a config the game may override.
Before the root looks for its service scope, it instantiates each mount's prefab under the mount's `parent` (or the
mount itself). With `participatesInLifecycle`, the outermost lifecycle participants of the instance (anywhere inside
it, with no participant above them in the instance) initialize, enter, exit and dispose after the authored ones; a
participant below another stays owned by it. Shutdown and a failed initialization destroy the instances. A mounted
prefab must not contain a `UnitySceneServiceInstaller`: installers stay in the scene and reach the content through
the mount's `Instance`.

Scoped lifetimes initialize in registration order and shut down in reverse
order. A local scope owns only the lifetime registrations declared by its own
installers. It may resolve shared services from a parent provider, but it never
initializes or shuts down the parent's lifetime collection. Persistent
definitions therefore stay alive across additive scene handoffs and are
released only during application shutdown with their Addressable handles.

Scene-root activation is failure-atomic. The root records a participant as an
attempt before calling `Enter`; an exception or cancellation exits that
participant and every earlier attempted participant in reverse order. Cleanup
continues after individual exit failures, reports the original activation
failure first, and leaves the initialized root available for a later enter
retry.

## Authoring workflow

Use `Tools > Unity Architect > Scenes > Scene Catalog` to inspect, open, and
play catalog scenes. Catalog play starts through Bootstrap so application
services and GameFlow remain valid even when authoring a Splash, Loading, Menu,
or gameplay scene directly.

The top-level **Scenes** menu sits alongside Tools. Its scene entries come from
the default SceneCatalog; selecting an entry immediately opens it after Unity's
modified-scene confirmation. **Play or Stop** always starts through Bootstrap,
whatever scene is open and whatever the *Play Catalog Scenes Through Bootstrap* preference says; the open scenes
come back on Stop. Unity's own Play button follows that preference for catalog scenes, and plays any other
scene on its own. Neither introduces a route override to the selected scene. **Open Scene Catalog**
opens the full authoring window. The previous main-toolbar dropdown is removed.

Dynamic native scene entries use a small Unity 6.3 internal Menu API adapter,
refreshed after project/config/Undo changes rather than during menu validation.
A Unity upgrade requires compatibility verification; if the methods are absent,
the tool reports the limitation and the static Scene Catalog command remains.

When no `SceneCatalog` asset exists, use the window's **Create...** button to
choose its project folder and filename. The operation is Undo-aware, selects
the created asset, and the button remains hidden once a catalog exists.

The Scene Authoring wizard creates or repairs the Unity scene structure,
Addressables entry, `GameScene` config, and Catalog registration as one
validated workflow with Undo and rollback. Use that workflow instead of
manually repeating the four registrations. Mutating actions remain disabled in
Play Mode.

The `GameScene` Inspector resolves and displays its `SceneAsset`, stable
Addressables address, and group without exposing the address as a free-form
field. Use **Repair Scene Registration...** from that Inspector when the scene,
address, group, config, or Catalog entry must change so the four owned records
cannot drift independently.

Scene and `GameScene` config paths remain directly editable and also provide a
project file picker for choosing their folder and filename. If the project has
not configured Addressables yet, the wizard can create the official default
settings and groups in place, then immediately continue the scene workflow.

The existing Catalog window and wizard are the module's required Editor
surface. Runtime scene state belongs in one focused Scene diagnostics page. It
uses a selected-scene workflow so its control count remains constant as the
catalog grows; no additional Editor window or Runtime Debug page is needed.

Generated structure uses the same role vocabulary as authored scenes:
`<SceneName>SceneRoot` owns lifecycle and `<SceneName>Services` owns the
optional local or shared service scope. Template output must not introduce a
parallel hierarchy convention that consumers then need to rename manually.

## Performance validation

Scene loading is intentionally serialized to prevent overlapping ownership
commits. Preloading reduces visible gaps but does not prove smoothness: profile
Addressables I/O, activation, root discovery, service initialization, canvas
rebuilds, asset upload, managed allocations, and worst-frame time in a
Development Build on the target device.
# Editor scene selection and cancellation ownership

`GameScene` assets select only scenes registered in Addressables. The searchable
picker stores the stable address while showing the scene asset, group, and path.
If an in-flight Addressables load is cancelled, the loader awaits unload before
the caller may retry, so retries cannot overlap ownership of the same scene.

## Address picker freshness

The GameScene Inspector retains the Addressables address string contract. A picker
selection commits only if the target is unchanged and the address still uniquely
resolves to the same SceneAsset shown when the picker opened. A removed, renamed
or reassigned address leaves the stored value intact and shows a message to reopen
the picker. An accepted selection supports Undo.


### Editor owner selection

The Catalog field and the native Scenes menu share one project-scoped GUID selection. Select the catalog once in Scene Catalog; rename/move retains its identity. A deleted or explicitly cleared selection stays unassigned until repaired. Initial discovery selects only a unique catalog. GameScene registration uses this same owner. Dynamic menu labels remain unique even when scene names contain suffixes, separators or reserved menu names; asset IDs and addresses do not change.

A scene from a read-only package (installed from a registry, Git or a tarball) cannot be opened: the Scenes menu marks it `(read-only package)` and disables it, and Open is disabled in Scene Catalog and the GameScene Inspector. Play still works and runs through Bootstrap without opening the scene. Only the scenes the game runs with (its catalog's and its feature sets') play through Bootstrap; any other scene, saved or unsaved, plays on its own, so a test scene stays a test scene.
