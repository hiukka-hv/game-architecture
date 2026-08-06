# Persistent scene rules

The Persistent scene owns long-lived services that are not required before
`LoadPersistentServicesStep` completes.

## Hierarchy convention

- `PersistentServices` contains the single `UnitySharedSceneServiceScope`.
- Every module has one direct child named `<Module>Service`.
- Every module child has exactly one `<Module>ServiceInstaller` derived from
  `UnitySceneServiceInstaller`.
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
step after `LoadPersistentServicesStep` first.

Current dependency graph:

`SaveServiceInstaller -> SettingsServiceInstaller -> AudioServiceInstaller`

`SaveServiceInstaller -> SettingsServiceInstaller -> LocalizationServiceInstaller`

`SaveServiceInstaller + FeatureFlagsServiceInstaller -> RemoteConfigServiceInstaller`

`SaveServiceInstaller -> LocalNotificationsServiceInstaller` (mobile assembly)

Settings registers its schema migrations during scene lifetime initialization,
before `LoadSettingsStep` runs. Add exactly one migration for each adjacent
schema version; never skip versions or silently downgrade a newer save.

`GameSettingsPersistence` initializes after the schema registry, subscribes to
settings changes, debounces writable saves, and flushes before the scene scope
is disposed. A newer or unmigratable settings save is read-only for the entire
session so an older client cannot overwrite it.

Remote Config loads its cache through Save, keeps local defaults valid when no
provider is assigned, and synchronizes only the `feature_flags.` Boolean subset
into Feature Flags. Fetch ordering, retry, timeout, and continue behavior remain
explicit in `RefreshRemoteConfigStep`; the installer does not start network
work while the Persistent scene is being composed.

Local Notifications also keeps initialization passive: composing Persistent
does not request operating-system permission or schedule content. Features own
those decisions, while the service persists only its logical-to-native ID
registry so cancellation cannot affect notifications from other SDKs.
