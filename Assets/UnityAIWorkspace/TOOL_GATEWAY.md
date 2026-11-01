# Tool Gateway — Batch C (2026-10-28)

**Scope:** Core Tool Registry and guarded Tool Gateway are implemented as isolated components. 36/36 simulated checks PASS in Unity 6000.3.10f1 (Villians-Escape). No Test gameplay input, write-capable Unity tool, general permission authority, or per-task Agent transport is connected. Batch E1 separately registers a limited read-only Test ledger/scene inspector with a user-initiated single-call consent; see `TEST_INTEGRATION.md`.

## Implementation map

- `Core/Tasking/WorkspaceToolRegistry.cs`: fixed registry of module/tool entries, `WorkspaceToolRisk` (ReadOnly/ProjectMutation/ExternalSideEffect), `WorkspaceToolMode` (Any/EditMode/PlayMode), registered target resolver and executor.
- `Core/Tasking/WorkspaceAuthorizedToolGateway.cs`: implements `IWorkspaceAuthorizedToolGateway`; reads task/host context, reserves tool call via Task Store CAS, requests host authorization, rechecks context, dispatches registered executor and persists a final/unknown receipt.
- `Editor/WorkspaceGatewayDiagnostics.cs`: manual isolated mock tests, at `Tools > Unity AI Workspace > Diagnostics > Run Gateway Tests`.

## Single call lifecycle

```text
Module request -> registry lookup (must be registered)
  -> trusted target resolver + live context checks
  -> Task Store Running, bound project/knowledge revision check
  -> no unresolved prior tool intents
  -> CAS reserve (only winner of a new intent may dispatch)
  -> host permission policy with exact scope + time-limited receipt
  -> live context and task revision recheck
  -> executor -> journal receipt -> result
```

A duplicate key and same arguments is a no-op and never dispatches again. Same key with different arguments fails. Concurrent stale CAS fails; no automatic retry. If a call is cancelled or the executor throws **after dispatch begins**, the outcome is recorded as `OutcomeUnknown`, and future calls are blocked until an independent observation reconciles the receipt. If authorization fails before dispatch, the reserved intent is logged as Blocked.

Passing a read-only risk does not bypass the policy: an allow decision and exact scope are always required. For ProjectMutation or ExternalSideEffect, the policy must attest explicit user approval. The decision binds project ID, project revision, module ID, task ID, tool ID, resolved target, UTC expiration and a receipt reference. The receipt reference is recorded alongside the tool outcome; it is **not** execution evidence by itself.

## Trusted host responsibilities — still to implement

1. Build an Editor context provider that **observes** actual Unity Play/Edit/compile/connection state and a verified project baseline revision, not AI text or untrusted tool output.
2. Build a permission authority that issues and verifies real user approval receipts (single-call/session policy, exact action/target scope, expiry and revocation). Merely constructing `WorkspaceToolPermissionDecision(allowed:true)` from untrusted inputs is **not** secure.
3. Register trusted tool-specific target resolvers that validate all arguments, paths, scopes, symlinks and capabilities before returning the target identifier.
4. Implement domain executors that run Unity APIs only on main thread, respect Edit/Play prerequisites, guard raycast/gameplay state, support undo/rollback where possible and produce observable evidence.
5. Task Coordinator (Batch D) must serialize shared Agent turns and write-side effects, and integrate task cancellation and cross-process restart/reconnect handling.
6. Treat authorization receipt strings and the SHA-256 journal chain as audit metadata, **not cryptographic authenticity or tamper-proof permissions**.

Gateway checks a snapshot immediately before dispatch but cannot guarantee an external Editor state never changes during the tool action; the trusted executor/Coordinator must recheck. A change in the task between reserve and receipt may leave a safely unresolved intent for recovery.

## Diagnostics

On 2026-10-28, Unity Console:

`[Unity AI Workspace] Gateway Batch C PASS (36 checks). Mock tools only; no Unity project mutations.`

Covered registry collision/module isolation, read-only and mutation permission, denial, wrong target/expired scope, unregistered tool, Edit vs Play, offline/compiling and revision drift, duplicate call/key mismatch, journal audit, executor timeout with OutcomeUnknown and observation-based reconciliation, cancellation and pre-dispatch context change.

Tests use `WorkspaceTaskStore` in a fresh OS temp directory, a fake context provider and fake executor. They delete generated files after completion. Manual diagnostics do **not** run on Unity startup or domain reload.

**Not yet proven:** production user approval flow, filesystem/symlink path security, cross-process transaction stress, thread-safety/Unity main thread, live gameplay interactions, actual cancel of an in-progress Unity operation, Agent scheduling, UI visual regression or export smoke-test.

## Next steps

Batch D: trusted Editor providers + Task Coordinator + single shared Agent turn scheduling + baseline checks and recoverable lifecycle. Only after that is validated should Batch E incrementally adapt Test without touching `AIPlaytesterData/ledger.json`, existing conversation or game input guards.

## Editor one-time approval authority (added after Batch C)

`Editor/WorkspaceEditorActionApprovalPolicy.cs` is an opt-in main-thread `IWorkspaceToolPermissionPolicy` implementation. It prompts a real Unity Editor user with the precise project, task, step, tool, target, revision, risk/mode and full bounded arguments. Human rejection is the default; the same idempotency key is not prompted twice within a policy instance. Acceptance creates a short-lived, scope-bound receipt that the existing Authorized Gateway checks and persists. `Editor/WorkspaceHumanApprovalAndLiveSmoke.cs` has a **Preview One-time Permission** menu for a mock nonexistent target; it never calls any executor. `Verify Editor Permission Authority` had **18/18 synthetic PASS** without UI or live tool calls. Do not treat this as a production grant for write/gameplay: no real write-capable tool registration or scene/asset mutation authority has been wired. Refer to `EDITOR_PERMISSION_AUTHORITY.md`.
