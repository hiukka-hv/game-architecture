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

The registry is saved through `ISaveService`. `CancelGroupAsync` and
`CancelAllOwnedAsync` cancel only native IDs registered by this service; they
never call a platform-wide cancel-all API that could remove notifications
owned by another SDK. Logical IDs, repeat ownership and stable group keys
survive application restart. `IsOwnedAsync` checks one exact logical ID after
loading that registry, allowing a Game-owned UI to restore its durable state
without maintaining a second preference key.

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

The Unity provider listens to Unity's static focus and quitting events after
initialization and unsubscribes when its scope disposes it, so a stale provider
never answers focus changes.

Open `Tools > Unity Architect > Local Notifications > Local Notifications
Manager` to create or select the configuration, edit the Android channel and
presentation options, and configure Unity Mobile Notifications platform
settings. Its **Notifications** tab creates and edits reusable
`LocalNotificationTemplate` assets, reports duplicate logical IDs, and keeps
runtime loading explicit through direct references instead of a global catalog.
The Create menu starts from one of four clear authoring modes: Daily, Delayed,
Scheduled local date/time, or Runtime. Each template appears as an independent
foldout row with a compact schedule, ID and validation summary; list order has
no runtime meaning.
The Manager applies Android restart recovery, exact scheduling and custom
activity only after an explicit **Apply Unity Settings** action. Android
Small/Large Icons remain in Unity's own Mobile Notifications settings, which
the Manager opens directly because Unity owns their import and build pipeline.

The Editor guard rejects a build when Unity's iOS automatic
authorization-on-launch setting is enabled. The Manager reports that conflict
and offers an explicit Repair action; it never mutates Project Settings during
domain reload. This keeps the runtime permission prompt under feature
ownership instead of package startup code.

After returning from system settings, call `RefreshAuthorizationAsync` to
publish the current OS permission in `Current`. The Unity adapter also checks
for notification-open responses when the application regains focus. Android
deduplicates the unchanged Activity Intent used by normal recent-list resumes.

## Scheduling

Create a reusable template in the Manager and assign it to a serialized
`LocalNotificationReference`. The property drawer offers the same four Create
options when the reference is empty. A template with a Daily, Delayed or
Scheduled preset can be scheduled directly:

```csharp
[SerializeField]
private LocalNotificationReference dailyRewardNotification;

LocalNotificationOperationResult result =
    await notifications.ScheduleAsync(
        dailyRewardNotification,
        payload: "daily_reward",
        cancellationToken);
```

Choose Runtime when Game state owns the exact occurrence, such as energy
recovery. Runtime templates require an explicit schedule so an omitted value
cannot silently create the wrong reminder:

```csharp
await notifications.ScheduleAsync(
    energyFullNotification,
    LocalNotificationSchedule.At(energyReadyAt),
    payload: "energy_full",
    cancellationToken);
```

For localized or dynamic content, resolve the text in Game and override only
that occurrence:

```csharp
var content = new LocalNotificationContent(localizedTitle, localizedBody);

await notifications.ScheduleAsync(
    dailyRewardNotification,
    content,
    LocalNotificationSchedule.Daily(9, 0),
    payload: "daily_reward",
    cancellationToken);
```

This module does not depend on Localization. The operating system stores the
resolved text at schedule time; changing the app language later does not rewrite
an already scheduled notification. The raw
`ScheduleAsync(LocalNotificationRequest)` API remains available for advanced
or generated runtime content.

Supported schedules are immediate, delay, absolute `DateTimeOffset`, and daily
local time. `LocalNotificationSchedule.Immediate()` uses the earliest portable
Unity Mobile Notifications interval of one second; it does not synchronously
display an in-app message. One-time ownership is removed after a verified
notification-open response; daily ownership remains so it can be cancelled
later.

`Group` is optional. Blank means no operating-system grouping. Reuse a stable
key such as `daily_rewards` when related notifications should share an Android
group and iOS thread. Keys allow letters, numbers, periods, hyphens and
underscores; duplicate Group values are intentional. Use
`CancelGroupAsync("daily_rewards")` to cancel every owned notification in that
group without affecting ungrouped notifications, another group, or native
notifications created by another SDK.

## Boundaries

- Editor and non-mobile platforms report `Unsupported`; they do not fake a
  successful schedule.
- Notification title, body and payload are stored by the operating system. Do
  not put secrets or sensitive personal data in them.
- Android channel importance is effectively immutable after creation. Use a
  new channel ID when changing importance-related presentation behavior.
- Android Small Icons must use a monochrome alpha silhouette. Large Icons may
  use color. iOS uses the application icon for standard local notifications.
- Exact Android scheduling adds restricted permissions. Leave it disabled
  unless exact delivery is essential to the product and store policy permits
  it.
- Device delivery timing is controlled by the operating system. Compilation
  cannot prove delivery timing; verify permission, delivery, tap payload,
  reboot persistence and timezone changes on target Android and iOS devices.

## Creating a template from a reference field

Create captures the empty reference and its serialized owner. The workflow
rechecks that owner before opening the save dialog, after choosing a path, and
before assignment. A changed or destroyed owner, reordered collection, occupied
reference, or busy Editor rejects the operation. Canceling the save dialog
creates nothing. If the owner changes during asset creation, the new template
is retained at the chosen path and a message explains how to assign it manually
or undo creation. Existing references are never overwritten by a stale callback.
