# Crash-Safe Save Commits

## Problem and Context

An atomic-replace save can still appear missing after an interrupted fallback
when the previous destination has already moved to a backup but the temporary
file has not yet moved into place. Cancellation can also report failure after
observable storage mutation if it is checked after the commit point.

## Invariants

- A committed destination is the current value.
- If the destination is missing and a backup exists, the backup is the last
  recoverable value and must be restored before normal access.
- A temporary file without a destination or backup is uncommitted and must not
  be promoted without a separate integrity guarantee.
- Cancellation is honored before mutation starts. After the first irreversible
  mutation, the operation completes its commit or rollback and reports that
  outcome instead of reporting cancellation for already-mutated state.
- A checksum detects accidental corruption; it does not provide authenticity or
  protection against deliberate modification.

## Reusable Procedure

1. Serialize a complete snapshot before entering storage mutation.
2. Write the snapshot to a temporary file in the destination directory.
3. Check cancellation before replacing the destination.
4. Replace atomically when the platform supports it. For a fallback, move the
   destination to a backup, move the temporary file to the destination, then
   remove the backup.
5. On later access, reconcile remnants under the same storage lock: keep a
   present destination, otherwise restore a present backup, and discard an
   uncommitted temporary file.
6. Version integrity metadata. New writes include a payload checksum while
   readers continue accepting explicitly supported legacy formats.
7. For multi-file destructive operations, check cancellation before the first
   deletion and then finish the selected mutation set without another
   cancellation boundary.

## Failure Modes and Boundaries

- File replacement and durability guarantees differ by filesystem and platform.
- A successful managed write does not by itself prove data reached stable
  storage after power loss.
- Checksum validation detects changed bytes only for formats that contain a
  checksum. Legacy data remains dependent on serializer validation.
- Recovery must be serialized with read, write, existence, and deletion work.
- Large payload serialization and Base64 envelopes can allocate materially;
  profile representative save sizes before changing the wire format.

## Project Evidence

- `UnityFileSaveStorage` serializes storage operations with one gate, writes via
  temporary and backup files, and now reconciles interrupted replacements.
- `VersionedSaveService` writes envelope format 2 with a SHA-256 payload
  checksum while retaining raw legacy and envelope format 1 reads.
- The affected Systems Save, Unity Save adapter, and Game assemblies compiled
  successfully after implementation.

Device crash injection, forced process termination during each replacement
phase, and representative payload profiling remain required before claiming
platform durability or performance.
