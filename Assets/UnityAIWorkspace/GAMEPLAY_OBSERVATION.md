# E3 Gameplay Observation — Phase 1 (2026-10-28)

**State:** source applied and compiled in Unity 6000.3.10f1 / Villians-Escape. The Unity bridge confirmed real gameplay scenes `services` and `menu` while playing, but **has not verified an end-to-end E3 snapshot PASS**. The bridge menu allowlist is empty. No gameplay input, autonomous AI play, screenshot, or write-capable capability has been activated.

## Design

- `Editor/WorkspaceGameplayObservation.cs`: `WorkspaceGameplayObservationScope`, `WorkspaceGameplaySnapshotCollector`, DTOs and `WorkspaceGameplayObservationExecutor`.
- `Editor/WorkspaceGameplayObservationTask.cs`: strict `test.observe-gameplay` registration (`playtest` module, `PlayMode`, `ReadOnly` risk), one-task/one-call consent, module plan/execute/verify and on-demand runner.
- `Editor/WorkspaceGameplayObservationDiagnostics.cs`: **manual-only** Play Mode integration diagnostic with 16 assertions and an OS-temp-only Task Store/observation output. There is no InitializeOnLoad startup test.

The collector reads only loaded Unity scenes, Transform hierarchy, active flags, Camera/Renderer/Canvas counts, UI `Selectable` identity/kind/interactable state, bounded UI text and approximate normalized screen-center coordinates. It does NOT read arbitrary script private fields or call input handlers. The max budgets are **1500 visited objects**, **72 UI candidates** and **128 KiB** per JSON snapshot. Truncation is explicit; a truncated snapshot is incomplete. Screen positions and IsInteractable are candidates only, not raycast or obstacle verification.

## Consent, persistence, evidence

The operator manually invokes the tool from the Editor menu; the scoped read consent is valid for a single `test.observe-gameplay` call, target `playmode:bounded-observation`, exact TaskId, revision, module and two-minute deadline. The current application is a local deterministic observation task; **Codex is not called for this step**.

`WorkspaceGameplayObservationScope.Revision` uses a per-Play-session random ID plus SHA-256 of loaded saved scene asset bytes and project identity. A new session invalidates the old revision. This **is NOT a full gameplay-state hash** (in-memory health, moves, currency, UI visibility etc. can change per frame). It intentionally fails closed on Play pause, compile, or missing unsaved/runtime-only scene paths; gameplay state can change between observations. A task cannot assume otherwise.

A snapshot is atomically saved as a local JSON file under `<project>/UnityAIWorkspaceData/Observations`, outside Assets, and the Task Store uses `<project>/UnityAIWorkspaceData/Tasks`. The executor checks the selected target and exact empty arguments, writes the snapshot, and creates `gameplay-observation:sha256:<hash>` evidence. The verifier re-hashes the persisted file and checks current Play-session identity and loaded scene baseline. Export the **plugin sources only**; never package Task Store, observed game data or local credentials.

All actions still require future trusted authorizers and capability-specific safe executors. The existing Test workflow, `AIPlaytesterData/ledger.json`, `GameplayObserver.Dispatch` and game scripts are unchanged. The scoped read permission does not grant click, drag, restart, file write, shell or general MCP access.

## How to verify in Unity

1. Open Villians-Escape and enter **Play Mode**. Wait until the intended gameplay/UI is loaded and Play is not paused.
2. Use **Tools > Unity AI Workspace > Diagnostics > Verify Gameplay Observation**. This reads live state into a disposable OS temp directory and checks task completion, one reservation/executed receipt, permission receipt, verification receipt, snapshot counts and limits, file SHA-256, current play-session revision and unchanged Test ledger.
3. Confirm the Unity Console shows `Gameplay E3 Observation PASS (16 checks)`. A FAIL/Blocked result must be investigated before continuing. The diagnostic deletes its temporary files afterward.
4. Use **Tools > Unity AI Workspace > Diagnostics > Capture Gameplay Observation** to create a persistent snapshot and journal outside Assets. Read its JSON in `UnityAIWorkspaceData/Observations` and confirm it reflects the current loaded scene and UI. This command does not play the game or call the AI model.
5. Exit Play Mode. Restarting Play produces a new revision and requires a new task; no automatic replay or background scanning.

The developer-side bridge could start Play and read actual runtime hierarchy but did not have permission to trigger Editor menu commands. An experimental Play auto-hook did not return an observable PASS and was **removed**. The manual test above is therefore the release criterion; no unsupported PASS claim is made.

## Following phases — not yet implemented

**E3 phase 2:** optional screenshots/state-signal adapters, with explicit privacy and capture bounds, and evidence linkage for task-scoped planning. **E3 phase 3:** a small, allowlisted Play Mode action catalog (tap/drag/wait/restart) with real user permission and per-action raycast/precondition validation, cancel/recovery and no invisible side effects. **E3 phase 4:** autonomous AI plan/observe/act/verify loop, budget and timeout limits, failure classification, and regression against old Test runs. Do not silently migrate the legacy ledger or start gameplay input when only Observation is approved.
