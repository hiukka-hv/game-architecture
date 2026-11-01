# Test Integration — Batch E1 (2026-10-28)

**Status:** validated read-only Test task pipeline; **NOT an autonomous AI gameplay tester**.

Unity 6000.3.10f1, Villians-Escape: compiler clean and the integration diagnostic reported
`[Unity AI Workspace] Test E1 real read-only PASS (9 checks). Real ledger and saved scene read; no gameplay/Agent turn run.`

## Implementation

- `Editor/WorkspaceTestReadOnlyIntegration.cs`: `WorkspaceTestInspectionScope`, `WorkspaceTestReadConsent`, `WorkspaceTestReadExecutor`, `WorkspaceTestReadModule`, `WorkspaceLocalInspectionAvailability` and `WorkspaceTestReadOnlyRunner`.
- `Editor/WorkspaceTestIntegrationDiagnostics.cs`: manual smoke test using the actual current Test ledger and saved Unity scene, but a **temporary Task Store**.
- `Core/Tasking`: existing Task Store, Tool Registry, Authorized Gateway, Coordinator and transition rules unchanged.

The user-triggered entry point is:

`Tools > Unity AI Workspace > Diagnostics > Run Read-only Test Task`

It creates a new Task ID and a separate task journal outside Assets under `UnityAIWorkspaceData/Tasks`. It reads the **current** `AIPlaytesterData/ledger.json` using `TestRunStore.Load` without calling Save, Publish or AgentExchange. No gameplay input, Codex turn, scene mutation or prefab edit occurs. The menu command is not a startup hook.

A repeatable disposable smoke diagnostic is:

`Tools > Unity AI Workspace > Diagnostics > Verify Test Read-only Integration`

The diagnostic creates its Task Store in a unique OS temporary directory, asserts nine properties (completion, Test identity, one intent, one executed receipt, user-initiated scoped consent, verification with evidence, persisted completed state and unchanged read scope), then deletes the temp journal. Diagnostics are manual only, not automatically run after compilation.

## Bounded baseline and security

For this **one read-only tool only**, `WorkspaceTestInspectionScope.Revision` hashes:
- the saved active `.unity` scene bytes and its project-relative path,
- the existing Test ledger JSON bytes (or an explicit absent marker),
- the project identity.

It requires idle Edit mode and a loaded, saved, non-dirty active scene. On compile, Play mode, unsaved scene or inaccessible files, it fails closed.

This is **NOT** a complete Project Knowledge revision: C# source, prefab dependencies, Resources, Addressables, importer settings, runtime state and other assets are NOT covered. Never reuse this limited revision for file writes, gameplay actions, Dev module changes, or level design.

The `WorkspaceTestReadConsent` is created inside the explicitly clicked entry point, bound to the exact project/module/task/tool/target/revision and UTC expiry. It permits only one read-only action. It is **not** a general user approval authority or cryptographic proof. Mutation and external side-effect tools remain disabled pending a real production approval/authorization workflow.

The `WorkspaceLocalInspectionAvailability` adapter is explicitly local/deterministic: its `CanStartTask` is not a claim that Codex is signed in. No Agent model/effort is consumed or configured for this task. The existing Test Chat and MCP workflow are preserved without modification.

## Limitations and next steps

This validates one end-to-end task boundary against **real project data** but not AI plan generation or gameplay. For the next E2/E3 stages, design and verify:
1. A **trusted comprehensive project knowledge revision** for each capability, declaring coverage and missing dependencies.
2. A single-owner **per-task Codex turn adapter** (thread/turn identifiers, explicit completion/failure, no mixing conversations with legacy Test, cancellation and reload behavior).
3. An actual user-approved, scoped, time-bound permission authority for modification and gameplay tools.
4. A Test gameplay observation/interaction adapter that preserves existing input and evidence guards, staged rollout behind explicit opt-in; verify via regression before replacing any legacy route.
5. A shared Task UI once real task history/status can be listed and inspected safely.

**Do not migrate, overwrite or export the legacy `AIPlaytesterData/ledger.json` or `conversation.json`.** No Design or Dev module is operational yet.

## E2 opt-in Codex planning task (no gameplay)

`WorkspaceTestCodexTaskRunner.cs` offers a separate Codex planning task with Task ID, isolated thread/turn ID and E1 read-only status verification. It requires manually opening the Diagnostics menu, signed-in Codex, and a saved scene. The existing Test conversation/ledger is not rewritten. This is NOT a gameplay Test adapter and no production write approval is available; see `CODEX_TASK_TURNS.md`.

## E2 note

The manual Codex planning command is expected to block in the legacy Test app-server while `ai_playtester` MCP is configured. This prevents bypassing the Task Permission Gateway. Existing E1 local read-only tests and legacy Test Chat are unchanged; live Agent planning needs a separate verified tool-free host before use.

## E3 phase 1 — Gameplay Observation

The new `test.observe-gameplay` tool is a separate, bounded **read-only** Play Mode capability, with its own scoped consent and Task Store. It does not call legacy `GameplayObserver.Dispatch` or change AIPlaytesterData. The menu is manual and requires active, unpaused Play Mode. A Play session nonce + loaded saved scene asset hashes serve as a scoped revision; changes to in-memory game variables are observations, not project revision drift. Run `Verify Gameplay Observation` in Play Mode before accepting the first real snapshot. See `GAMEPLAY_OBSERVATION.md`.
