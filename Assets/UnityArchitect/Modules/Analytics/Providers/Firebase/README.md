# Firebase Analytics Provider

This optional adapter maps `UnityArchitect.Systems.Analytics` events to Google
Analytics for Firebase. The shared Firebase runtime owns `FirebaseApp`
initialization; this provider owns Analytics collection state only.

The provider follows the Analytics service collection state, which starts from
`AnalyticsConfig.CollectionEnabled` and can change at runtime. Platform
configuration keeps collection disabled before managed startup. Whenever
collection changes, the adapter also sets Consent Mode with `SetConsent`:
analytics storage follows collection, and the three advertising types (ad
storage, ad user data, ad personalization) stay denied, because no consent
source grants them yet (`FirebaseAnalyticsProvider.CreateConsent`). A consent
source for advertising will change `CreateConsent`; until then nothing else
should call `SetConsent`, or the next collection change overwrites it.

Firebase accepts at most 25 parameters per event, 40-character event and
parameter names, and 100-character standard string values. Provider validation
rejects invalid events before they enter the queue. The adapter prevalidates
and snapshots each event batch before logging. Firebase LogEvent is not a
transaction: a failure after partial delivery can lead to duplicates on retry.

User Properties are synchronized with `FirebaseAnalytics.SetUserProperty`.
The adapter enforces at most 25 active properties, 24-character names, and
36-character values for consistent Android/iOS behavior. Retired bindings send
a null value so Firebase clears data persisted by an older release. The adapter
validates the entire property batch and applies clears before sets. Its local
active-name bookkeeping reflects each successfully completed SDK call, not
an atomic transaction or an inventory of externally persisted properties. Register
reportable properties under Analytics > Custom Definitions in Firebase
Console.

Fresh-project setup imports `com.unityarchitect.integration.firebase`, then
this adapter. Package Setup installs the shared EDM4U requirement from its
official Git UPM path and installs the official Firebase App and Analytics UPM
archives. Add
`google-services.json` for Android or `GoogleService-Info.plist` for iOS. Do not
mix Firebase UPM and `.unitypackage` installation methods.

## DebugView workflow

Open `Tools > Unity Architect > Analytics > Firebase DebugView` to inspect
connected Android devices and explicitly enable, disable, or query the Firebase
Analytics debug property. The tool uses the ADB bundled with the running Unity
Editor by default. A per-machine override may supply `adb`, `adb.exe`, `./adb`,
an absolute executable path, a working directory, package ID, device, and
editable argument templates. These settings use `EditorPrefs` and do not alter
the provider asset.

The Editor tool executes ADB only after a button press and does not use a shell.
Cancellation and timeout cover process output completion; superseded or closed
window operations cannot publish stale UI results. Android startup metadata is
checked as XML and iOS collection keys are replaced idempotently.
Successful local compilation does not prove device connection, Firebase
project configuration, event upload, or DebugView display; verify those on the
target device and in the Firebase Console. For iOS, launch with
`-FIRDebugEnabled` or `-FIRDebugDisabled`; Xcode/device automation remains
manual.

## Local verification boundary

The optional Firebase Analytics test assembly is enabled only when the Firebase
Analytics, Firebase App, and UniTask package versions satisfy the same
constraints as the runtime adapter. It verifies config-limit validation,
factory isolation, event and User Property validation before queue mutation,
and repeated provider initialization while collection is disabled. This keeps
the local test deterministic and does not initialize Firebase.

Enabling collection, Firebase runtime startup, platform credentials, upload,
DebugView display, consent/privacy policy, background delivery, and
target-device performance remain explicit external or device checkpoints.
Provider disposal rejects further work immediately and schedules collection
disable on the main thread if Firebase was initialized. The application must
own one active Analytics provider and coordinate shutdown before replacing it;
native SDK completion and cross-provider ownership remain integration checks.
