# Diagnostics

Diagnostics supplies the Unity runtime host for the engine-independent debug
page contracts in `UnityArchitect.Core.Diagnostics`. Projects own their page
providers and register only recurring workflows that are useful during
development or on-device QA.

## Composition

Create pages with `DebugPageBuilder`, register each provider as an
`IDebugPageProvider` collection service, then configure
`UnityRuntimeDebugHost` using `Configure(DiagnosticsUiConfig, bool isAllowed)`.
The config owns presentation; the explicit permission belongs to composition. In this project,
`DebugFeatureInstaller` owns that composition and attaches the host to the
application object only when runtime diagnostics are enabled.

Register the host as an `IApplicationShutdownHandler` after the modules used by
its pages. The Game installer uses declared module dependencies so reverse
shutdown stops Diagnostics before GameFlow, routes and their dependencies.
`ShutdownAsync(CancellationToken)` is a Unity-main-thread owner operation: it
rejects new work, cancels the lifetime, disables rendering and drains the active
action before returning. Caller cancellation cannot abandon that drain. A
provider that ignores cancellation can delay shutdown; it is not forcefully
terminated. Repeated shutdown is safe; restarting the same stopped host is not
supported. `OnDestroy` retains cancellation as a fallback, not as a substitute
for awaited application shutdown.

`UnityRuntimeLogBuffer.StopCapture()` stops subscription/callback capture
idempotently on the Unity main thread, retaining the bounded snapshot for
inspection. Host shutdown stops capture even when the application GameObject
survives. After the active operation settles, the host releases cached pages
and callbacks to avoid retaining disposed service graphs.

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

The host defaults to denied until composition explicitly permits it. Unity build
type does not grant access. This game's `GameRuntimeConfig` allows Diagnostics
only in Sandbox with EnableDiagnostics selected; Production registers neither
the host nor page providers/QA editors. Other consumers must supply their own
permission and gate registrations consistently. The former
The former build-enable fields and build-derived permission method have been removed.
Destructive buttons require a second tap, but that confirmation and the local
configuration are not authentication boundaries.

Changing draft controls, changing pages, closing the Hub or a control failure
invalidates pending destructive confirmation. Long operation errors use a
bounded summary region with a pointer to Logs; the region must not grow with
the full exception text. Physical readability remains a device checkpoint.

The host respects the device safe area, scales for phone displays, cancels
in-flight operations when destroyed, and serializes interactive operations.
Value callbacks are cached for the configured refresh interval while the Hub
is open. They should still be fast, side-effect free, and return prepared
snapshots instead of scanning large runtime collections.

Page navigation uses previous/next touch targets plus one current-page button.
Tapping the current page opens a vertically scrollable picker whose entries do
not create their pages. Search, Copy and Reload share a compact toolbar;
the scale preserves at least 360 logical pixels across the short edge.
Primary touch targets are at least 56 logical pixels high.
Back or Escape dismisses the picker before it
closes the Hub; normal text-field caret and keyboard behavior is not replaced
by page-navigation shortcuts.

The closed Hub does not refresh page values. Its FPS launcher samples unscaled
frame time and updates its text at most four times per second. A separate red
badge counts Error, Exception and Assert records since Clear; opening it selects
Logs with the Error filter. Counts above 999 display as 999+ on the badge.
IMGUI and device profiling calls still have a cost while visible;
measure the Hub separately from normal gameplay performance.

The launcher is text without a button background. Its corner, font size in
screen pixels and safe-area offset are independent of the dialog UI scale.
The corner anchors measured text dimensions rather than a fixed empty frame;
no error-badge space is reserved when the count is zero. Touch height expands
inward without moving the text. Tap the text to open Diagnostics or the red
count to inspect errors. Close retains its existing position in the title bar.
Scene presents loaded scenes as separate name/state groups. A Technical details
toggle reveals activation, initialization, entry and source/address rows.

## Dev/QA data and logs

Game composition supplies Save data and Remote Config under DATA, and a bounded
runtime log page under LOGS. A page is justified by a repeatable workflow, not
by the existence of a module. Settings and localization playback/lookup pages
are no longer registered; Scene and Audio inspect background state rather than
duplicating player-facing controls. Time provides discrete speed and pause
actions instead of requiring a small slider.

Health explicitly reports service resolution, not operational readiness.
Provider state is shown separately where available. Pool inspection resolves
the application-owned pool even before Persistent is published. Remote Config
keeps Fetch available when there are no keys or the search matches nothing;
Apply and Clear still require a selected key.

- Data is runtime-first. The default Runtime source lists connected owners.
  All keys also exposes stored-only snapshots, clearly marked as not applied to
  runtime. Storage enumeration/read failures do not remove connected runtime
  editors. Runtime mode does not enumerate storage. Stored previews are read
  only when requested and still read complete files;
  the 16 KiB preview limit is not an I/O or allocation budget.
- Edit a draft, then confirm Apply or Apply & Save. Apply does not explicitly
  persist, but normal autosave or later gameplay saves may persist that state.
  Revert Draft reads runtime again; it does not undo an already applied change.
  Storage and runtime are not treated as one universal transaction: mission
  Apply & Save persists before publishing live values, whereas Settings keeps
  its existing runtime/autosave model and reports an unconfirmed flush explicitly.
- Settings, mission rewards and best results use the generic typed editor, not field-by-field adapters.
  It supports public-field serializable DTO snapshots, scalars, nested objects,
  arrays and List<T>. Select a container to add an item/create an empty object,
  or a direct list item to remove it. These are draft-only operations.
  Private state, Unity objects, polymorphic graphs, dictionaries and unsupported
  DTO types require an explicit adapter; this is not arbitrary object mutation.
  Limits are 16 levels, 4096 traversed nodes, 512 list items and 64 KiB per string.
  Traversal happens on read/edit/apply, not in the per-frame drawing path.
- Gameplay scene lifetime registers the original reward/result repositories.
  Owners reject conflicting drafts under their normal operation gates and keep
  existing save keys/schemas. Changing LastClaimedSequence can permit reward
  reclaims: this is a QA state edit, not a verified purchase or ad completion.
  The open result popup observes reward changes and ignores stale asynchronous
  reads. Best-result presentation remains tied to its normal result preparation.
- Settings registers its editor after loading its actual save key and drains it
  during shutdown. Opening or refreshing the page never registers an owner.
  Read-only storage can still permit runtime edits, but cannot expose Save.
  Unconnected stored schemas and production purchase entitlements remain read-only.
- A dirty draft blocks key/source/filter changes until Apply or explicit Revert.
  Controls follow owner capabilities; the owner rechecks before committing.
  Apply results separately report runtime publication and persistence. Null
  outcomes mean unconfirmed, not failed. After an uncertain write, reload and
  inspect storage before another write; the page never automatically replays Apply.
- Scene shutdown cancels and drains editor leases before unregistering them.
  A stale UI lease cannot write into a replacement scene.
- Remote Config: opening the page loads the current keys; inspect base/effective values, apply a typed
  session override, clear it, or fetch again. Overrides pass through the normal
  snapshot applier and change notification. They survive fetches within the
  current service lifetime but are never persisted into the cache. Consumers
  which read only at startup still require their normal re-entry/reload path.
- Logs: capture starts when enabled composition attaches the log buffer, not
  when the page opens. It cannot recover earlier startup messages. The buffer
  retains 200 entries with bounded message/stack text; Refresh creates a stable
  newest-first snapshot on opening, Refresh, or filter changes. Info, Warning
  and Error filters preserve original Unity log types. Picker rows use severity
  colors; the selected message and expandable stack trace are separate.
  Copy one entry or the filtered snapshot; Clear empties the capture buffer
  and resets the session error count. Eviction does not reset that count.
  Common credential-marked
  lines are redacted, but callers must not log secrets and QA must review
  exports for personal data. There is no persistent log file or automatic upload.

`DebugActionRow`, `DebugChoice`, and `DebugTextArea` provide reusable controls
without giving the host access to module APIs. Action rows measure labels and
wrap into equal-sized columns. Multiline values are cached at the configured
refresh interval and use a scrollable text area. Device keyboard, touch
selection, and visible layout still require phone validation.

`DebugPageBuilder.OnOpen` supplies an optional asynchronous page-open operation;
the host serializes it with other actions using its lifetime cancellation token.
`DebugChoice.SelectAsync` lets selection finish its read before another action.
`When` hides controls without an applicable owner or schema; it does not bypass
validation inside the action. Pages stay cached rather than being recreated
while a user types. New providers should use these callbacks for I/O, not value
getters or render-time polling.

To support an ordinary runtime DTO, compose RuntimeDebugDataEditor<T> with
one snapshot reader, one typed apply callback and a capability reader at its existing owner lifetime.
Return a DebugDataSnapshot containing a detached DebugDataDocument. The owner
must compare the baseline, validate all candidate values, commit under its
existing gate, and notify its consumers. Diagnostics never infers authority
from a call to Load<T>, scans live services, or becomes a second state store.
Keep special business validation with the owner, not in the field renderer.

Return DebugDataApplyResult with the actual runtime and save outcomes. Storage
exceptions do not prove that nothing was written. Preserve owner transaction
semantics rather than forcing every module into a runtime-first commit order.
For replaceable player/session data, pass an opaque context object and display
label to DebugDataSnapshot. Allocate a new context on every replacement,
including A -> B -> A. Check the baseline under the owner's normal write gate.
Scalar and collection drafts retain that identity. Labels and Player IDs are
not concurrency tokens. Profile selection/loading stays outside Diagnostics.

DebugDataEditorRegistration uses the existing scene lifecycle. The registry is
composed only when Diagnostics is enabled, with operations on the Unity main
thread. Existing load/save APIs and module Save are unchanged. New DTOs still
need target-platform/AOT and consumer-refresh evidence before declaring them
fully supported on a device.

## Configuration

`DiagnosticsUiConfig` controls initial visibility, UI scale,
reference short-edge resolution, FPS corner/font/offset, refresh interval, the
footer performance summary, and destructive confirmation duration. Confirmation
uses `DestructiveConfirmationSeconds` for both the second-tap deadline and its
message. The default remains 3 seconds; custom values must be finite and positive.
The launcher refresh cadence remains independent from the value refresh interval.
The existing Inspector
is sufficient because the asset has only direct configuration fields; this
module intentionally adds no custom Editor window.
