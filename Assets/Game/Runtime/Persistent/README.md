# Persistent scene rules

The Persistent scene owns long-lived services that are not required before
`LoadPersistentServicesGameFlowStep` completes.

## Source layout convention

- Group each project adapter under `Runtime/Persistent/<Module>` even when the
  module currently has only one installer. Add synchronizers and other
  project-owned integration behavior beside that installer.
- Keep mobile-only adapters under `Runtime/Persistent/Mobile/<Module>` and keep
  `UnityArchitect.Game.Mobile.asmdef` at the shared `Mobile` boundary.
- These folders express module ownership, not new assembly boundaries. Do not
  create an empty module folder before its first project-owned implementation.

## Hierarchy convention

- `PersistentSceneRoot` contains the single `UnitySharedSceneServiceScope` so
  every installer below the scene root participates in the same provider.
- `Services` groups service-only modules. Each module has one direct child
  named `<Module>Service` and exactly one `<Module>ServiceInstaller` derived
  from `UnitySceneServiceInstaller`.
- A module that owns a visible hierarchy may be a direct child of
  `PersistentSceneRoot`. `ApplicationUi` is the current example and keeps its
  installer, scope, Canvas, and presentation subtree in one prefab beside the
  `Services` group.
- Installer execution order comes only from `Dependencies`; hierarchy order is
  visual and must never be used as a runtime dependency.
- If a module needs a Unity host component, keep the host on the same GameObject
  as its installer. Audio is the reference example.
- A pure C# service does not receive an empty host component. Its installer is
  still kept on a dedicated GameObject so ownership remains visible.
- Serialized configuration belongs to that module's installer. Do not place
  persistent module configuration on Bootstrap.

## Lifetime convention

- Register services into the shared scene `ServiceCollection`; consumers access
  them through the parent/shared provider rather than `FindObjectOfType`.
- Services that allocate resources implement and register
  `ISceneServiceLifetime` so initialization and shutdown are awaited.
- The installer validates scene references and config before registering any
  service.
- Missing, duplicate, or circular installer dependencies fail while preparing
  the scene, before any consumer can enter it.
- A module may create runtime children only below its own module GameObject.
- Persistent services must not depend on Menu or other transient scenes.

## Bootstrap boundary

Keep a service in Bootstrap only when GameFlow needs it before the Persistent
scene is initialized. Moving such a service requires moving its dependent flow
step after `LoadPersistentServicesGameFlowStep` first.

Current dependency graph:

`SaveServiceInstaller -> SettingsServiceInstaller -> AudioServiceInstaller`

`AudioServiceInstaller -> UiSensoryFeedbackServiceInstaller` (Haptics is optional)

`SaveServiceInstaller -> SettingsServiceInstaller -> LocalizationServiceInstaller`

`SaveServiceInstaller -> RemoteConfigServiceInstaller`

`SaveServiceInstaller -> LocalNotificationsServiceInstaller` (mobile assembly)

`LocalizationServiceInstaller + NetworkServiceInstaller + SchedulerServiceInstaller -> ApplicationUiServiceInstaller`

`NetworkServiceInstaller` composes the package from `UnityNetworkConfig` and
adds the Game-owned `IConnectivityGate`. The package reports technical state;
the gate evaluates a caller-supplied access policy. Startup checks the
application policy after settings and quality are ready, before remote work.
`OnlinePreferred` continues in degraded mode, while a future
`OnlineRequired` route or feature may block within its own flow and UI scope.

`ApplicationUi` is initialized through `ISceneServiceLifetime`, not through
the active `UnitySceneRoot`. It therefore survives route activation and exit,
shuts down with Persistent, and reuses Persistent's one `EventSystem`.

Settings registers its schema migrations during scene lifetime initialization,
before `LoadSettingsGameFlowStep` runs. Add exactly one migration for each adjacent
schema version; never skip versions or silently downgrade a newer save.

`GameSettingsPersistence` initializes after the schema registry, subscribes to
settings changes, debounces writable saves, and flushes before the scene scope
is disposed. A newer or unmigratable settings save is read-only for the entire
session so an older client cannot overwrite it.

Configure its local save window through **SettingsServiceInstaller > Persistence >
Save Debounce Seconds**. The default is 0.5 seconds; zero schedules the next update
instead of writing inline during a settings change. The installer and service
capture this configuration, so later asset edits do not change an active owner.
Nonfinite, negative or unrepresentable durations are rejected. This policy is
independent of cloud auto-save and account deadlines. Save Now and shutdown flush
without waiting for the window. A failed save remains dirty for explicit recovery;
disposal cancels pending scheduling without treating unsaved data as persisted.

Remote Config loads its cache through Save and keeps local defaults valid when
no provider is assigned. Fetch ordering, retry, timeout, and continue behavior
remain explicit in `RefreshRemoteConfigGameFlowStep`; the installer does not start
network work while the Persistent scene is being composed.

Local Notifications also keeps initialization passive: composing Persistent
does not request operating-system permission or schedule content. Features own
those decisions, while the service persists only its logical-to-native ID
registry so cancellation cannot affect notifications from other SDKs.

### Editor Player ID QA copies

Open Tools > Unity Architect > Player Progress > Player Progress Manager. Choose
an explicit cloud configuration, configure its Editor lookup adapter, enter a
Player ID and fetch. Select a snapshot explicitly. In Play Mode, connect the
Bootstrap-owned game and use the local-copy action to reload through Init. Exit
QA restores the previous local profile; retry resumes an interrupted route.

The copy uses its own local namespace and never signs in as the lookup subject.
QA adds no game-feature restrictions. Lookup access is provider-owned and
Editor-only. Unity requires a project-authorized short-lived read bearer token,
kept masked in memory; use the adapter's documentation button for access setup.
New clouds supply `IPlayerProgressEditorLookupProvider`; they reuse the dialog and
QA lifecycle. Configuring a runtime login does not grant administrative lookup.

## Runtime dialog player lookup

Modules > Player Progress now includes Player ID, Fetch player data, explicit
snapshot choice, Use player copy, Exit player copy and recovery retry. The
provider-neutral service invalidates results after ID or cloud-caller changes,
cancels obsolete reads and drains ownership before shutdown. Apply uses the
existing distinct QA namespace and Init route owner; normal account ownership
and original local progress remain intact. Ordinary game features have no new
QA restrictions.

Unity Cloud Config owns optional QA Lookup > Script Name. Blank leaves normal
login/save/load unchanged. Device cross-player reads require deploying the
readonly Cloud Code gateway and configuring its server-owned protected caller
grant. No privileged credential is embedded in the build. See
`Tools/UnityArchitect.PlayerProgressQa/README.md` for server capacity policy,
deployment and device acceptance. Local compilation/tests do not close deployed
cloud access or physical device keyboard/network/Init acceptance gates.
