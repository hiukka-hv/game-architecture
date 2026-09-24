# Diagnostics

Diagnostics supplies the Unity runtime host for the engine-independent debug
page contracts in `UnityArchitect.Core.Diagnostics`. Projects own their page
providers and register only recurring workflows that are useful during
development or on-device QA.

## Composition

Create pages with `DebugPageBuilder`, register each provider as an
`IDebugPageProvider` collection service, then configure
`UnityRuntimeDebugHost` with a `RuntimeDebugConfig`. In this project,
`DebugFeatureInstaller` owns that composition and attaches the host to the
application object only when runtime diagnostics are enabled.

Provider identities are validated and sorted during host initialization, but
pages are created only when selected or copied. A page is then cached for the
host lifetime. Provider creation failures are contained in a cached error page
so a faulty module cannot repeatedly throw from the render loop. Provider IDs
must be unique without regard to case, and the created page ID must match its
provider ID.

Keep each provider focused and keep the page count small. Asset authoring
belongs in Editor tools; focused tests and logging are better homes for
one-off probes and internal counters.

Project composition must resolve provider dependencies from an explicit owner.
Application services and shared scene services are separate scopes; a debug
provider must not fall back from one to the other when a registration is
missing. A missing service should remain visible as unavailable or as a
scope-specific action error so configuration defects are not masked.

## Runtime policy

Development builds are enabled and release builds are disabled by default.
Enabling the Hub in a release build can expose state-changing or destructive
controls, so it must be an explicit project decision with an appropriate
access policy. Destructive buttons require a second tap, but that confirmation
is not an authentication boundary.

The host respects the device safe area, scales for phone displays, cancels
in-flight operations when destroyed, and serializes interactive operations.
Value callbacks are cached for the configured refresh interval while the Hub
is open. They should still be fast, side-effect free, and return prepared
snapshots instead of scanning large runtime collections.

Page navigation uses previous/next touch targets plus one current-page button.
Tapping the current page opens a vertically scrollable picker whose entries do
not create their pages. Compact screens stack Search above equal Copy and
Refresh actions so text remains readable and every primary touch target stays
at least 56 logical pixels high. Back or Escape dismisses the picker before it
closes the Hub; normal text-field caret and keyboard behavior is not replaced
by page-navigation shortcuts.

The closed Hub does not refresh page values or calculate its FPS summary. Its
small IMGUI launcher remains active in enabled builds so it can be opened on a
device. IMGUI and device profiling calls still have a cost while visible;
measure the Hub separately from normal gameplay performance.

## Dev/QA data and logs

Game composition supplies Save data and Remote Config under DATA, and a bounded
runtime log page under LOGS. A page is justified by a repeatable workflow, not
by the existence of a module. Settings and localization playback/lookup pages
are no longer registered; Scene and Audio inspect background state rather than
duplicating player-facing controls. Time provides discrete speed and pause
actions instead of requiring a small slider.

- Save data: load keys, filter, select, and read a stored snapshot. Version-2
  envelopes display decoded payloads with a checksum result; previews are
  limited to 16 KiB of stored bytes. Reading uses the storage owner and is an
  explicit action, not a per-frame scan. The storage read itself still loads
  the complete file; the preview limit is not an I/O or allocation limit.
- Writes are restricted to an initialized, writable owner. Currently only
  GameSettings has a typed field editor. Apply calls that owner's setters and
  participates in its normal autosave; Save explicitly flushes the current
  settings. Other schemas, including purchase entitlements, remain read-only.
  A field changed since selection must be reselected before applying a draft.
  This is not a generic arbitrary-JSON save editor.
- Remote Config: load keys, inspect base/effective values, apply a typed
  session override, clear it, or fetch again. Overrides pass through the normal
  snapshot applier and change notification. They survive fetches within the
  current service lifetime but are never persisted into the cache. Consumers
  which read only at startup still require their normal re-entry/reload path.
- Logs: capture starts when enabled composition attaches the log buffer, not
  when the page opens. It cannot recover earlier startup messages. The buffer
  retains 200 entries with bounded message/stack text; Refresh creates a stable
  newest-first snapshot. Filter text applies on Refresh. Copy one entry or the
  filtered snapshot; Clear empties the capture buffer. Common credential-marked
  lines are redacted, but callers must not log secrets and QA must review
  exports for personal data. There is no persistent log file or automatic upload.

`DebugActionRow`, `DebugChoice`, and `DebugTextArea` provide reusable controls
without giving the host access to module APIs. Action rows measure labels and
wrap into equal-sized columns. Multiline values are cached at the configured
refresh interval and use a scrollable text area. Device keyboard, touch
selection, and visible layout still require phone validation.

## Configuration

`RuntimeDebugConfig` controls build availability, initial visibility, UI scale,
refresh interval, and the footer performance summary. The existing Inspector
is sufficient because the asset has only direct configuration fields; this
module intentionally adds no custom Editor window.
