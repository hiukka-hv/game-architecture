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

Tune concurrent banner and toast capacity, toast lifetime, and queued overflow
in `InAppNotificationConfig`. Tune offsets, durations, and easing on each
prefab's `InAppNotificationMotion`. Motion uses unscaled time so notifications
remain responsive while gameplay is paused. Runtime code does not select
sprites, colors, dimensions, motion offsets, or durations.
