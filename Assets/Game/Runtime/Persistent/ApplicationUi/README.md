# Application UI

`ApplicationUi` is the Persistent-owned UI scope for application-level
presentation that must remain independent from an active route. It currently
owns in-app banner and toast notifications.

Route screens, route popups, HUD, chat, and feature UI remain owned by their
route or feature. Application UI must not become a catch-all UI root.

The scope is initialized and shut down through the Persistent scene service
lifecycle. It uses the existing Persistent `EventSystem` and does not create a
second input owner.
