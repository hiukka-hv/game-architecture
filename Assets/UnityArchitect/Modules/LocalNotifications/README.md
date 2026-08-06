# Local Notifications

Offline notification scheduling for Android and iOS through Unity Mobile
Notifications. The module does not provide push messaging or contact a server.

## Ownership

- `UnityArchitect.Systems.LocalNotifications` owns validation, logical IDs,
  permission-aware operations, lifecycle state and the durable ownership
  registry.
- `UnityArchitect.Platforms.Unity.LocalNotifications` owns Unity package calls,
  Android channel creation, iOS/Android permission mapping and main-thread
  marshalling.
- Game content decides when to request permission and which reminders to
  schedule. Initialization never displays a permission prompt or schedules
  content automatically.

The registry is saved through `ISaveService`. `CancelAllOwnedAsync` cancels only
the native IDs registered by this service; it never calls a platform-wide
cancel-all API that could remove notifications owned by another SDK.

## Composition

Add `LocalNotificationsServiceInstaller` to its own direct child under the
Persistent scene's `PersistentServices` object, assign a
`LocalNotificationsConfig`, and keep its declared dependency on
`SaveServiceInstaller`. The installer belongs to the mobile-only
`UnityArchitect.Game.Mobile` assembly.

The module intentionally has no required GameFlow step. A feature may call
`InitializeAsync` when it needs notification state; all public operations also
initialize the service safely on first use. Call `RequestAuthorizationAsync`
only from an explicit user-facing action or a clearly explained onboarding
moment.

The Editor guard disables the package's iOS automatic authorization-on-launch
setting and rejects a build if it is enabled again. This keeps the runtime
permission prompt under feature ownership instead of package startup code.

## Scheduling

Use stable logical IDs so scheduling the same reminder updates the same native
notification:

```csharp
var request = new LocalNotificationRequest(
    "daily_reward",
    "Reward ready",
    "Your daily reward is available.",
    LocalNotificationSchedule.Daily(9, 0),
    payload: "daily_reward");

LocalNotificationOperationResult result =
    await notifications.ScheduleAsync(request, cancellationToken);
```

Supported schedules are delay, absolute `DateTimeOffset`, and daily local time.
One-time ownership is removed after a verified notification-open response;
daily ownership remains so it can be cancelled later.

## Boundaries

- Editor and non-mobile platforms report `Unsupported`; they do not fake a
  successful schedule.
- Notification title, body and payload are stored by the operating system. Do
  not put secrets or sensitive personal data in them.
- Android channel importance is effectively immutable after creation. Use a
  new channel ID when changing importance-related presentation behavior.
- Device delivery timing is controlled by the operating system. Compilation
  cannot prove delivery timing; verify permission, delivery, tap payload,
  reboot persistence and timezone changes on target Android and iOS devices.
