# Save

The Save module provides engine-independent save contracts, schema migration,
and a Unity file-storage adapter. Game code should normally use
`IVersionedSaveService` for production data and reserve the unversioned
`ISaveService` API for intentionally simple or externally versioned payloads.

## Composition

Add `SaveModule` and `UnitySaveModule` to the Persistent service scope.
`UnitySaveModule` requires a `SaveConfig`, declares its dependency on
`SaveModule`, and stores files below `Application.persistentDataPath`. Module
dependencies control ordering; scene hierarchy and Inspector component order
must not.

Open `Tools > Unity Architect > Save > Save Manager` for the shortest setup
path. When no `SaveConfig` exists, the window offers `Create Save Config…` and
lets the user choose its project path. Asset creation is Undo-aware, detects an
existing config instead of duplicating it, and is disabled while the Editor is
playing, compiling, or updating. Assign that config to project composition,
then register both modules.

Save keys accept only letters, numbers, hyphens, and underscores. Validate a
complete immutable snapshot before calling save. The Unity JSON serializer
supports the normal `JsonUtility` serialization rules, so payload types must be
compatible with those rules.

Use `[SaveKey]` on a serialized string to get the shared Save key field in the
Inspector. The persisted value is read-only during normal inspection. While it
is empty, **Generate** creates a lowercase hyphen key from the owning asset name
through the common `SaveKeyGenerator`; `RemoteConfig`, for example, becomes
`remote-config`. Once a value exists, **Rename** opens a draft without changing
the serialized value. Only **Save** validates and commits that draft; **Cancel**
or leaving the draft uncommitted preserves the original key. This makes the
storage migration risk of a key rename explicit while retaining Undo support.

## Versioning and migration

Register one-step migrations through `ISaveMigrationRegistry` before loading a
payload that may require them. Each migration advances exactly one nonnegative schema
version. A migration cannot start at `int.MaxValue`; the transition from
`int.MaxValue - 1` to `int.MaxValue` remains valid. `IVersionedSaveService.TryLoadAsync` distinguishes success, missing
data, corruption, newer schemas, and missing migrations without silently
overwriting the stored file.

Current compatibility:

- raw legacy payloads are interpreted as schema 0;
- envelope format 1 remains readable;
- envelope format 2 is written for new saves and contains a SHA-256 checksum
  of the serialized payload.

`VersionedSaveLoadResult.Success` reports whether the load produced a usable
value. `WasMigrated` additionally reports a successful value upgraded from an
older schema.

The checksum detects accidental payload corruption. It is not encryption,
authentication, cheat prevention, or protection from deliberate modification.
Do not add a configuration boolean backed by an application-embedded key and
call it secure encryption. Sensitive data requires an explicit data-protection
provider with platform key storage and migration policy; authoritative
anti-cheat state belongs on a trusted server.

## Atomic replacement and recovery

Writes occur on a worker task behind one storage gate. Data is written to a
temporary file and then replaces the destination. When native replacement is
unavailable, the adapter uses a destination backup during the fallback commit.

Before read, write, or existence checks, storage reconciles interrupted commit
remnants under the same gate:

- an existing destination remains authoritative and stale remnants are removed;
- when the destination is missing and a backup exists, the backup is restored;
- a temporary file without a destination or backup is uncommitted and removed.

`ISaveInspection.ListKeysAsync` includes both committed destination keys and keys
with a recoverable backup. Results are unique and sorted with ordinal comparison;
uncommitted temporary files and unrelated files are excluded. Listing never moves,
deletes or rewrites files. The existing read, write and existence paths own recovery
when the caller subsequently accesses a key.

This protects the last recoverable value during managed replacement failures.
Filesystem durability after power loss remains platform dependent and must be
validated on target devices.

## Cancellation and lifecycle

Cancellation is honored before a write commit or destructive operation begins.
After observable mutation starts, the operation completes its commit or cleanup
instead of reporting cancellation for state that already changed. `DeleteAll`
therefore checks cancellation before deletion and then finishes the selected
save-file set.

Both `TryLoadAsync` APIs check cancellation before calling storage and immediately
after its read completes, including when the key is missing. A canceled read does
not become a `NotFound` result. Read failures do not write default data or migrate
the stored file automatically. If a replacement serializer returns a null versioned
envelope, the load reports `Corrupted` instead of dereferencing the missing object.
Storage failures still propagate; they are not reclassified as missing or corrupt data.

The Unity storage adapter cancels queued work during disposal and rejects new
operations afterward. Concurrent or repeated disposal has one atomic lifetime
owner, so the cancellation source is released once. Disposal signals shutdown;
it does not synchronously wait for an active file commit or block Unity's main
thread. The semaphore remains valid for operations that still need to release it.
Application shutdown should flush owning persistence services before the Persistent
scope is disposed.

## Tooling and performance

Use the Save Manager Editor for repeated inspection, import, export, and cleanup
of development saves while the app is not running. It identifies raw legacy,
envelope v1, and envelope v2 files; validates v2 checksums; and rejects corrupt
imports. Mutating operations are disabled during Play Mode. Runtime Debug does
not expose raw save probes; Settings Debug owns the recurring settings
persistence workflow and Service Health owns availability checks.

The top-level **Data** menu sits alongside Tools; the previous main-toolbar
dropdown is removed.
It opens Save Manager, reveals the chosen save folder, or clears saves,
PlayerPrefs, or both. Destructive actions are disabled while the Editor is busy
and always require confirmation. Save cleanup is scoped to the configured save
directory and includes owned `.save`, backup, and temporary artifacts.

File I/O runs away from the Unity main thread, but serialization happens before
storage and can allocate according to payload size. Versioned JSON saves also
allocate for UTF-8, Base64, and the envelope. Profile representative payloads
on the target device, avoid saving every frame, debounce frequent changes, and
split large domains only when measurements justify it.

### Choosing the destructive-operation scope

Editor tools auto-select a SaveConfig only when exactly one exists. With multiple
configs, use Data > Open Save Manager and assign its typed Save Config field.
Run config-specific operations from that window. The window retains its serialized
selection across Editor reloads. The menu does not infer the runtime installer's
config from asset ordering. Clear All requires an unambiguous config; Clear
PlayerPrefs remains a separate project-wide command.

Save deletion confirmations show the config and resolved directory. Before opening
the confirmation and again before mutation, tools reject Play Mode, compilation,
import, a destroyed config or a changed directory. Save Manager also rejects a
changed selection. Canceling preserves data. Clear All validates before either
save-file deletion or PlayerPrefs deletion starts; it is not a transactional
rollback across filesystem failures and PlayerPrefs.


### Editor owner selection

Save Manager and the native Data menu share one project-scoped GUID selection. Select Save Config in the Manager; Data actions then use that exact config. Rename/move retains the selection; deletion or clearing does not fall back to another config. Initial discovery selects only a unique config. Directory enumeration errors abort the action rather than presenting a misleading zero file count. Confirmation and idle-Editor checks still apply; selection preferences never modify player saves.
