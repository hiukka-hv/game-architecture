# Task Store v1 — Batch B storage and recovery (2026-10-28)

**Implemented independently; NOT connected to Test/Agent/GUI execution.**

## Files and API

- `Core/Tasking/WorkspaceTaskJournal.cs`: schema-versioned DTOs, event types, tool dispositions, detached read snapshot and conflict/corruption exceptions.
- `Core/Tasking/WorkspaceTaskStore.cs`: Create/Read/InspectBackup, Transition, RecordApproval, RecordRevalidation, ReserveToolCall, ResolveToolCall and RecordVerification.
- `Editor/WorkspaceTaskStoreDiagnostics.cs`: optional manual local verification via `Tools > Unity AI Workspace > Diagnostics > Run Task Store Tests`.

`WorkspaceTaskStore` requires an explicit absolute or relative directory from its host, normally OUTSIDE `Assets`. It does not choose a default data root, create tasks on startup, alter Test ledger, or run tools. The host must validate the project context and scope.

Each project/module/task identity is hashed to a distinct journal filename; the file stores the unhashed IDs and validates them on load. Data uses `DataContractJsonSerializer`, schema version 1 and an ordered event array. Events are *logically* append-only, but each commit rewrites the entire JSON journal to a temporary file and atomically replaces the previous file; it is **not** a physical append-only log.

## Commit behavior

1. Acquire an exclusive `.lock` file using `FileShare.None` for each task.
2. Load and replay the full event chain; reject invalid schema, IDs, revisions, event hashes or illegal transitions.
3. Compare `expectedRevision` with the current event count (optimistic concurrency / CAS).
4. Validate the proposed event, append it with UTC timestamp and SHA-256 hash of previous content.
5. Write a unique temp file; flush to disk; replace the live journal atomically with a `.bak` copy, then release lock.

The hash chain detects accidental corruption and broken history, but **is not a cryptographic signature or defense against an attacker who can rewrite files and hashes**.

Current limits: at most 20,000 events per task and 16 MiB journal on read. No compaction/archival protocol, multi-file atomic transaction, task index/listing, or schema migrator has been implemented.

`Read` fails closed on corrupt data; neither it nor `InspectBackup` automatically restores stale backup data. Recovery requires a separately reviewed, explicit host action. Snapshot events are detached from persisted data so callers cannot mutate files by editing a read result.

## Tool idempotency / interruptions

`ReserveToolCall` stores one durable tool intent keyed by `IdempotencyKey` and argument fingerprint **before** an external execution. A second reservation with identical input is a no-op; the same key with different input is rejected. **The store does not execute the call or grant permission.**

`ResolveToolCall` records an outcome. Timeout can be `OutcomeUnknown`. A previously unknown outcome may be reconciled with `Executed` or `Blocked` **only when an observed evidence reference is supplied**; that creates a new receipt event without calling the tool again. Final receipts cannot be overwritten.

A task with unresolved or still-unknown tool receipts cannot transition to `Verifying` or resume from a suspended state. `WaitingApproval` -> `Ready` requires an approval record; `Interrupted` / `Blocked` / `Paused` -> `Ready` requires revalidation. A `Completed` task requires a passing verification event with evidence.

These controls enforce store-level invariants only. The Batch C `WorkspaceAuthorizedToolGateway` checks registry membership, policy decisions, modes, task/project revision and receipts, but **the trusted Editor permission/context provider and real tool executors remain unimplemented**. See `TOOL_GATEWAY.md`.

## Verification: completed

On **2026-10-28**, in Unity 6000.3.10f1, project `Villians-Escape`, the temporary-directory self-test logged:

`[Unity AI Workspace] Task Store Batch B PASS (33 checks).`

Covered: create/read/duplicate create; stale revision; backup inspection; detached snapshots; approval denied/granted; reserved tool duplicate and argument conflict; missing and unknown outcomes; evidence-based reconciliation; verification/terminal states; reload-style revalidation; corrupt journal preservation; two store instances sharing a revision/lock; and same task ID isolated across two modules.

Test output is generated in a uniquely named OS temp directory and cleaned up. After verification, the test runner runs **on demand only**, not on Editor startup or domain reload.

**Not tested:** actual cross-process race stress, crash injection at every filesystem write boundary, every filesystem/platform implementation, concurrent multi-agent execution, Test gameplay, production approval semantics and Unity GUI behavior. Compile success and these 33 checks do not prove Task Coordinator or Permission Gateway integration.

## Next batch

Batch C Core registry/gateway is implemented and tested only with fake executors (36 checks). Do not automatically connect `EmbeddedCodexSession`, Playtester MCP or `AIPlaytesterData/ledger.json` to the store. Batch D must supply trusted Editor adapters and schedule a single shared Agent turn; Batch E will integrate Test incrementally with regression tests.

Maintain old stable module ID `playtest` while the UI displays **Test**. Do not package project-specific ledgers, Exchange evidence, tokens or temporary test output.
