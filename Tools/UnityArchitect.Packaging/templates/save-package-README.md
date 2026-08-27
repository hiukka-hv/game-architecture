# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core@0.1.0-beta.7`.
- No external Unity packages.

## Adoption

Open `Tools > Unity Architect > Save > Save Manager`. If no `SaveConfig`
exists, choose `Create Save Config…`, select its path under `Assets`, and assign
the resulting asset to project composition. Add `SaveModule` followed by
`UnitySaveModule(config)` in the Persistent owner. Module dependencies validate
the order without relying on hierarchy or Inspector component order.

Use `IVersionedSaveService` for production payloads. Register every required
one-step migration through `ISaveMigrationRegistry` before loading, validate a
complete snapshot, then save it with the current schema version. Use
`ISaveService` only for deliberately unversioned or externally versioned data.

Save keys and the configured directory name accept only letters, numbers,
hyphens, and underscores. Payloads serialized by the default Unity adapter must
follow `JsonUtility` rules.

Annotate serialized key strings with `[SaveKey]` to use the shared native
Inspector field. An empty field exposes **Generate**, which creates a valid
lowercase hyphen key from the owning asset name through the common Save
generator; generated and manually entered values remain editable and are
validated inline. Generate is hidden as soon as a value exists, never
overwrites an assigned key, and does not rename an existing key when the asset
is renamed later.

## Ownership and recovery

The Unity adapter serializes before file I/O, performs storage operations on a
worker task behind one gate, and replaces files through temporary and backup
paths. Reads and writes reconcile interrupted commit remnants before accessing
the destination. Cancellation is honored before observable mutation; once a
commit or destructive operation starts, cleanup completes deterministically.

Envelope format 2 stores schema metadata, Base64 payload data, and a SHA-256
checksum. Raw legacy payloads and envelope format 1 remain readable. Load
results distinguish missing data, corruption, newer schemas, and missing
migrations without silently overwriting the stored file.

The checksum detects accidental corruption only. It is not encryption,
authentication, or cheat prevention. Do not store credentials or sensitive
personal data without a separately designed protection provider and platform
key-storage policy.

## Editor tooling

Save Manager creates or selects `SaveConfig`, lists development save slots,
previews readable payloads, validates envelope checksums, and supports guarded
import, export, and cleanup. Mutating operations are disabled during Play Mode.
The module-owned `SaveKey` property drawer provides one consistent authoring
surface for save-key strings used by any consuming module.
No Runtime Debug page is added; recurring project-specific persistence state
belongs in the consuming project's existing diagnostics surface.

## Validation boundary

Compilation validates API and assembly compatibility. Test representative
payloads, migration chains, interrupted-write recovery, storage permissions,
shutdown flush, memory allocation, and power-loss behavior in Play Mode and on
target devices.

## Version

`{{VERSION}}` targets Unity {{UNITY_VERSION}}.
