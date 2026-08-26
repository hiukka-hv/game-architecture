# Application UI

`ApplicationUi` is the Persistent-owned UI scope for application-level
presentation that must remain independent from an active route. It currently
owns in-app banner and toast notifications.

Route screens, route popups, HUD, chat, and feature UI remain owned by their
route or feature. Application UI must not become a catch-all UI root.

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
prevents transient probe changes from flashing UI. A sustained unavailable
state owns one persistent warning banner; recovery releases that banner and may
show one transient success toast. Repeated states do not duplicate handles, and
shutdown cancels pending grace work and releases both notifications.

This coordinator is passive application feedback only. It does not navigate,
open a blocking popup, retry a request, or decide whether a feature may run.
An `OnlineRequired` consumer owns its blocking screen or popup in that
consumer's route/UI scope and asks `IConnectivityGate` for the decision.
