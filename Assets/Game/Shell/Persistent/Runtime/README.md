# Persistent scene rules

The Persistent scene owns long-lived services that are not required before
`LoadPersistentServicesGameFlowStep` completes.

## Source layout convention

- Group each project adapter under `Persistent/Runtime/<Module>` even when the
  module currently has only one installer. Add synchronizers and other
  project-owned integration behavior beside that installer.
- Keep mobile-only adapters under `Persistent/Runtime/Mobile/<Module>` and keep
  `UnityArchitect.Game.Mobile.asmdef` at the shared `Mobile` boundary.
- These folders express module ownership, not new assembly boundaries. Do not
  create an empty module folder before its first project-owned implementation.

## Hierarchy convention

- `PersistentSceneRoot` contains the single `UnitySharedSceneServiceScope` so
  every installer below the scene root participates in the same provider.
- `Services` groups the modules. Each module has one direct child named
  `<Module>Service` holding its installer derived from
  `UnitySceneServiceInstaller` (`SaveService` holds `SaveServiceInstaller`).
  `PresentationService` holds `UiSensoryFeedbackServiceInstaller`;
  `GameDebugService` also holds the `UnityUINavigationInstaller` of its popups.
- A module that shows UI keeps it outside `Services`, as a direct child of
  `PersistentSceneRoot`: `ApplicationUi` carries `ApplicationUiMount`, which
  mounts the prefab the `ApplicationUiConfig` names, while its installer stays
  on `Services/ApplicationUiService`; `DebugCanvas` holds the debug pull-down,
  `DebugLayer` and `PopupRoot`.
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

Current dependency graph (each installer's `Dependencies`):

`SaveServiceInstaller -> LocalGuestProfileInstaller -> PlayerProgressInstaller`
(PlayerProgress also depends on Save)

`PlayerProgressInstaller -> PlayerAccountInstaller`, `RewardsServiceInstaller`, `TutorialServiceInstaller`

`SaveServiceInstaller + PlayerProgressInstaller -> SettingsServiceInstaller`

`SettingsServiceInstaller -> AudioServiceInstaller`, `HapticsServiceInstaller`, `QualityServiceInstaller`,
`LocalizationServiceInstaller`

`AudioServiceInstaller -> UiSensoryFeedbackServiceInstaller` (Haptics is optional)

`SaveServiceInstaller -> RemoteConfigServiceInstaller`, `IAPServiceInstaller`

No dependency: `NetworkServiceInstaller`, `PrivacyServiceInstaller`, `AdvertisingServiceInstaller`,
`SchedulerServiceInstaller`, `GameDebugInstaller`

`NetworkServiceInstaller + RemoteConfigServiceInstaller -> AnalyticsServiceInstaller`
(when an operational collection switch is assigned)

`PrivacyServiceInstaller -> AnalyticsServiceInstaller` (when an Analytics Privacy
purpose is assigned)

`SaveServiceInstaller -> LocalNotificationsServiceInstaller` (mobile assembly)

`AnalyticsServiceInstaller + AdvertisingServiceInstaller + IAPServiceInstaller + PlayerProgressInstaller -> TrackingServiceInstaller`

`LocalizationServiceInstaller + NetworkServiceInstaller + SchedulerServiceInstaller -> ApplicationUiServiceInstaller`

`NetworkServiceInstaller` composes the package from `UnityNetworkConfig` and
adds the Game-owned `IConnectivityGate`. The package reports technical state;
the gate evaluates a caller-supplied access policy. Startup checks the
application policy after settings and quality are ready, before remote work.
`OnlinePreferred` continues in degraded mode. `OnlineRequired` blocks the
startup pipeline in `CheckConnectivityGameFlowStep` until connectivity returns,
through `IApplicationConnectivityRequirement`. Routes or features may still
declare their own online requirement inside their own flow and UI scope.

`ApplicationUi` is initialized through `ISceneServiceLifetime`, not through
the active `UnitySceneRoot`. It therefore survives route activation and exit,
shuts down with Persistent, and reuses Persistent's one `EventSystem`.

Settings registers its schema migrations during scene lifetime initialization,
before `LoadSettingsGameFlowStep` runs. Add exactly one migration for each adjacent
schema version; never skip versions or silently downgrade a newer save.

`GameSettingsPersistence` initializes after the schema registry, subscribes to
settings changes, debounces writable saves, starts a pending save at once when
the app goes to background, and flushes before the scene scope is disposed. A
newer or unmigratable settings save is read-only for the entire session so an
older client cannot overwrite it.

Configure its local save window through **SettingsServiceInstaller > Persistence >
Save Debounce Seconds**. The default is 0.5 seconds; zero schedules the next update
instead of writing inline during a settings change. The installer and service
capture this configuration, so later asset edits do not change an active owner.
Nonfinite, negative or unrepresentable durations are rejected. This policy is
independent of cloud auto-save and account deadlines. Save Now and shutdown flush
without waiting for the window. A failed save remains dirty for explicit recovery;
disposal cancels pending scheduling without treating unsaved data as persisted.

Remote Config loads its cache through Save and keeps local defaults valid when
no provider is assigned. `RefreshRemoteConfigGameFlowStep` only awaits the
refresh and reports progress; it propagates failures unchanged. Retry, timeout,
and continue behavior are the failure mode and timeout of that step asset in
`GameFlowPipelineConfig`. The installer does not start network work while the
Persistent scene is being composed.

Local Notifications also keeps initialization passive: composing Persistent
does not request operating-system permission or schedule content. Features own
those decisions, while the service persists only its logical-to-native ID
registry so cancellation cannot affect notifications from other SDKs.

### Player Progress configuration

*Tools > Unity Architect > Player Progress > Player Progress Manager* authors
cloud and login configuration only. Player lookup and QA copy actions are in the
runtime debug overlay, group Modules, page Player Progress, including when
playing in the Editor.

The project UnityCloudConfig references UnityCloudCodeLookupConfig, configured
with Module Name PlayerProgressQa and Function Name Lookup. The Inspector can
build and deploy the C# module explicitly. Assigning the asset alone does not
deploy anything or grant QA access.

## Runtime dialog player lookup

The debug page Modules > Player Progress includes Player ID, Fetch player data, explicit
snapshot choice, Use player copy, Exit player copy and recovery retry. The
provider-neutral service invalidates results after ID or cloud-caller changes,
cancels obsolete reads and drains ownership before shutdown. Apply uses the
existing distinct QA namespace and Init route owner; normal account ownership
and original local progress remain intact. Ordinary game features have no new
QA restrictions.

Each cloud config exposes an optional Lookup Provider asset reference. Create a
Unity asset through Create > Game > Cloud > Lookup > Unity Cloud Code, configure
Module Name and Function Name, then drag it into the cloud's Lookup Provider
field. The asset is the only lookup configuration source.
Removing it disables lookup while normal login/save/load remains available.
Unity Cloud Config has no inline Script Name field or legacy fallback.

To add another implementation, derive a configuration asset from
PlayerProgressLookupConfig, validate the owning cloud and return a fresh
IPlayerProgressQaLookupProvider from CreateProvider. The asset stores settings;
the provider owns requests, credentials and shutdown. The existing dialog,
complete snapshot selection, local QA copy and Init flow need no provider-specific
changes. The default serialized Inspector supports object selection and Undo.
Unity Cloud Code assets accept Unity cloud configs and capture their capacity
and timing settings. Other assets define their own compatibility and access.

For the Unity Cloud Code implementation, device cross-player reads require deploying the
readonly Cloud Code gateway and configuring its server-owned protected caller
grant. No privileged credential is embedded in the build. Gateway deployment,
server capacity policy and device acceptance are not documented in this
repository. Local compilation/tests do not close deployed
cloud access or physical device keyboard/network/Init acceptance gates.

### Unity Cloud Code lookup setup Inspector

Select UnityCloudCodeLookupConfig, or use Open Lookup Setup on its cloud config.
The Inspector edits Module Name and Function Name with Undo, lists every referencing cloud with its
configured environment, shows the linked Unity project ID, and validates local
lookup settings. Refresh Local Setup rebuilds cached ownership/validation.
Missing assignment, authentication, project link and incompatible clouds are
actionable local errors. Authoring is disabled during Play Mode/import/compile.

Install Missing Tools prepares verified .NET SDK/UGS CLI downloads and fills
machine-local executable paths. Detect Installed Tools reuses existing tools.
Check Tools and Build performs an isolated local .NET build and package check.
Build and Deploy Module confirms the chosen cloud's project/environment, invokes
UGS CLI with explicit target arguments, and reads back the endpoint specification.
Set machine-local .NET SDK and UGS CLI executable paths first; authenticate the
CLI in a terminal. Credentials and server-owned QA grants never enter the asset.
Cancellation after deployment starts reports an uncertain remote outcome; check
the target module before retrying. A successful endpoint check still requires
an authorized caller and an in-game player lookup test.
