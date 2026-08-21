# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.14`.
- `com.unityarchitect.save@0.1.0-beta.1`.
- `com.unityarchitect.threading@0.1.0-beta.2`.
- Unity Mobile Notifications `2.4.2`.

Unity Mobile Notifications is a direct package dependency. This package
provides local/offline notifications only; it does not install or initialize a
push messaging SDK.

## Adoption

Open `Tools > Unity Architect > Local Notifications > Local Notifications
Manager`. Create or select a `LocalNotificationsConfig`, configure its Android
channel and presentation options, then review Unity platform settings. Android
restart recovery, exact scheduling and custom Activity settings change only
when **Apply Unity Settings** is pressed. Configure Android Small/Large Icons
through the Manager shortcut to Unity's Mobile Notifications settings.

Use the Manager's **Notifications** tab to create reusable
`LocalNotificationTemplate` assets as Daily, Delayed, Scheduled, or Runtime
notifications. It shows a cached searchable list with standard foldout rows,
compact schedule/ID/status summaries, and inline Content, Schedule and Delivery
editing. It reports invalid or duplicate logical IDs. Assign templates through
`LocalNotificationReference`; its Inspector drawer offers the same Create menu
while the reference is empty. Templates are loaded by direct project
references, not by a runtime catalog or project scan.

In the consuming project's Persistent composition, register
`UnityLocalNotificationsModule(config)` after Save and Unity main-thread
services. The package does not create a Game installer or assume a scene
hierarchy.

Permission is explicit. Initialization never opens a system prompt or schedules
content. Request permission from a user-facing onboarding moment through
`ILocalNotificationService.RequestAuthorizationAsync()`. Unity's iOS automatic
authorization-on-launch setting is rejected at build time; the Manager reports
and repairs it explicitly.

## Runtime

Use a `LocalNotificationReference` with a template-owned Daily, Delayed or
Scheduled preset, or select Runtime and supply a delay/absolute/daily schedule
per occurrence. The template supplies the stable ID and default content. A
`LocalNotificationContent`
override supports localized or dynamic resolved text without adding a
Localization dependency. The raw `LocalNotificationRequest` API remains
available. Scheduling an existing logical ID updates the same native
notification. `CancelAllOwnedAsync` cancels only IDs owned by this service.

`Group` is optional and maps to Android grouping and the iOS thread identifier.
Use `None`, reuse an existing stable key, or create a key containing only
letters, numbers, periods, hyphens and underscores.

Call `RefreshAuthorizationAsync()` after returning from OS settings. Subscribe
to `Opened` to route a verified notification tap payload. One-time ownership is
removed after the tap; repeating daily ownership remains cancellable. The Unity
adapter checks tap responses during initialization and when the app regains
focus, while Android ignores an unchanged Activity Intent from a normal
recent-list resume.

## Validation boundary

Editor tests cover validation, explicit permission state, authorization refresh,
stable IDs, owned cancellation and tap ownership. Android/iOS permission UI,
delivery timing, icons, tap behavior, reboot recovery, timezone changes and
exact-alarm policy require target-device validation before release.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
