# Application UI

`ApplicationUi` is the Persistent-owned UI scope for application-level
presentation that must remain independent from an active route. It currently
owns in-app banner and toast notifications.

Route screens, route popups, HUD, chat, and feature UI remain owned by their
route or feature. Application UI must not become a catch-all UI root.

The Persistent scene mounts the prefab that `ApplicationUiConfig` names (`PersistentSceneRoot/ApplicationUi`,
an `ApplicationUiMount`); the shell's config names `Prefabs/ApplicationUi/ApplicationUi.prefab`. A game shows its own
application UI by adding its own `ApplicationUiConfig` to its feature set's configs; the prefab needs a `UnityUIScope`
on its root and no installer. `ApplicationUiServiceInstaller` sits on `Services/ApplicationUiService`, takes the
scope from the mounted instance, and resolves `InAppNotificationConfig` and `ConnectivityPresentationConfig` from the
game's configs as well.

The scope is initialized and shut down through the Persistent scene service
lifecycle. It uses the existing Persistent `EventSystem` and does not create a
second input owner.

`InAppNotificationService` owns logical notification identity, priority,
lifetime, visible capacity, and transient overflow. Banner and toast templates
remain inactive authoring assets under their respective containers. The
presenter rents one view per visible notification from the shared domain pool,
keeps each notification independent, and returns a view only after its exit
motion completes.

`Show` returns an issuance-bound `IInAppNotificationHandle`. A feature keeps
and disposes that handle when its own lifetime ends; transient notifications
still expire automatically. Disposing an older handle cannot dismiss a newer
notification that reused the same stable id. `Dismiss(id)` remains available
for application-level administrative cleanup rather than ordinary feature
ownership.

`SafeArea/NotificationStack` owns placement. `BannerLayer` is the first child
and stays nearest the safe top edge; `ToastLayer` follows it farther inward.
Anchors, padding, spacing, and alignment remain prefab-authored, so a project
can relocate either surface without changing notification or gameplay code.

Tune concurrent banner and toast capacity, toast lifetime, and queued overflow
in `InAppNotificationConfig`. Tune banner motion on
`InAppNotificationBannerMotion` and toast motion on
`InAppNotificationToastMotion`. Each prefab animates a `MotionVisual` child;
the layout-controlled notification root is never moved by transition code.
Motion and stack reflow use unscaled time so notifications remain responsive
while gameplay is paused. Runtime code does not select sprites, colors,
dimensions, placement, motion offsets, or durations.

`ConnectivityPresentationCoordinator` observes the Game-owned connectivity
gate using `ConnectivityPresentationConfig`. A short configurable grace period
prevents transient probe changes from flashing UI. `OnlinePreferred` uses a
transient warning toast, continues startup, and may repeat that toast at the
configured reminder interval while connectivity remains unavailable. Recovery
stops pending reminders and may show one transient success toast.

The application startup consumer resolves `OnlineRequired` through
`ApplicationConnectivityRequirement`. Its route-independent blocking popup
keeps the current loading visual alive, accepts an explicit Retry request, and
also closes automatically when the connectivity monitor reports recovery.
Expected offline state never becomes a GameFlow exception. Cancellation hides
the popup and releases its waiter during application shutdown.

The blocking popup composes the project-owned `LocalizedText` and
`ActionButton` prefabs. Its full-screen input mask remains outside the safe
area, while the content panel is safe-area fitted. Localization keys, grace,
reminder cadence, and recovery feedback stay config-owned; runtime code does
not select visual assets, dimensions, or placement.

Feature-specific online requirements still belong to their owning feature or
route UI scope. Application UI owns only the application-startup requirement
and must not become a general feature-popup host.

The Analytics consent popup is composed into this persistent visual scope so
it can block startup independently from a route, but Analytics owns its
requirement, configuration, decision, and GameFlow step. The popup and step are
optional composition: a game without an Analytics consent presentation config registers a
no-op requirement and shows no consent UI. A presentation config requires an
Analytics Privacy purpose, and the popup appears only while that purpose has no
decision yet. Advertising CMP, platform tracking,
age policy, and account data rights remain independently owned capabilities;
Application UI does not aggregate them into a generic Privacy manager.
