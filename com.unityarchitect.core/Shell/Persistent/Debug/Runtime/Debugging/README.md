# Game debug pages

Project-specific pages and data editors for the runtime Diagnostics host
(`UnityArchitect.Platforms.Unity.Diagnostics`). The reusable host, page registry and
log buffer are documented in the Diagnostics module README; this file describes what
the reference game registers on top of them.

## Pages: data and logs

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

## Data editors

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
