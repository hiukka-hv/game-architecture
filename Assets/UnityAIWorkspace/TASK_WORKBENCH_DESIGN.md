# Task Workbench — UI & Runtime Contract

Status: Batch 2 interface and read-only Test Planning integration, October 2026.
See [UI_DESIGN_SYSTEM.md](UI_DESIGN_SYSTEM.md) for shared components and styling.

## Goal

Tasks is the single place to create, supervise and inspect AI work in Unity.
It does not duplicate Chat history, gameplay tools or Role/Skill registries.
The UI expresses **actual** capabilities and permissions, never simulated ones.

## Current implemented surfaces

- Task list: authoritative journals, search/filter, statuses and selection.
- New Task: freeform request, direct `@Role` picker, provider-scoped Model/Effort
  selection via the dark `WorkspacePopupMenu` and visible permission mode.
- Task details: state, stage summary, last journal event, last 5 events,
  full journal, verification/evidence and a verified Project context link.
- `WorkspaceTaskActivityView` is a projection of Task Store snapshots. It
  refreshes with the dashboard revision check. No invented completion percentage.
- `WorkspaceTaskFocusService` remembers the selected asset or saved Scene
  path at request creation; this UI bookmark is distinct from proof of work.
  `Focus in Unity` only selects and pings an existing Project asset using
  `AssetDatabase`; it never loads or changes scenes.
- The current runnable path is **one read-only Test Planning turn**. The
  selected Tasks Model/Effort is passed to `WorkspaceTestCodexTaskRunner` and
  `WorkspaceTestCodexPlanModule`, not merely displayed in UI.
- `@Designer` and `@Developer` are discoverable contract roles but have no
  installed executors; UI prevents accidental dispatch to the Tester runner.
  The no-`@` path currently routes to Test Planning only and must not claim
  autonomous multi-role discovery yet.

## Layer boundaries

| Layer | Ownership |
| --- | --- |
| `WorkspaceTaskComposer` | Draft goal, explicit Role selection and Tasks model/effort UI; no authorization |
| `WorkspaceTaskRoleCatalog` | Built-in Role IDs and capability declarations (temporary until full Role Registry) |
| `WorkspaceTaskDraftSettings` | Per-project, per-provider Tasks override preferences; Agent Defaults untouched |
| `WorkspaceTaskDashboard` | Navigation, preflight, user confirmation, read-only journal projection |
| `WorkspaceTestCodexTaskRunner` | Existing request lifecycle, task ID, real Codex turn, journal and verification |
| `WorkspaceTaskActivityView` | Read-only latest/recent event UI, no arbitrary play/edit |
| `WorkspaceTaskFocusService` | Verified asset path links; UI navigation only |
| `WorkspaceTaskStore / Gateway` | Authoritative state and permissions, not replaceable by UI controls |

## New Task decision rules

1. Parse explicit `@Role`. Reject unrecognized/unavailable executors rather
   than silently routing specialized work to Tester.
2. If no `@Role`, state clearly that the current Auto mode is Test Planning;
   intelligent Role Resolver is not implemented.
3. Read Tasks Model/Effort overrides and validate them against the current
   Codex Planning Host catalog, where available.
4. Show confirmation for a **single** read-only, potentially quota-consuming
   Codex turn. Never claim asset edits or gameplay runs.
5. Record Task ID before the AI turn and never retry an uncertain result.
6. Record the Unity context asset as a *bookmark* only, not Task evidence.

## Activity & Focus

Display exact journal state, event UTC, event kind, latest summary, step ID,
tool ID and available evidence. On terminal Blocked, Failed or Interrupted,
keep that status visible and do not automatically resume. Additional saved
journal events are inspectable below the concise Activity panel.

Show Focus only if a path is an explicit `unity-asset:` evidence reference,
or the previously saved UI context asset. Check `Assets/` prefix, refuse
traversal and require `AssetDatabase.LoadMainAssetAtPath` to return an asset.
Do not interpret prose, model replies or unknown URIs as Unity asset paths.
Project navigation does not imply permission or test verification.

## Future batches (not active yet)

- Role & Skill Foundation: versioned built-in roles and skill packs, user
  overrides, Reset Default, reset-one/reset-role, upgrade diff and migration.
- Resolver: choose role(s) from goals, Project Knowledge and permitted
  executors, provide reasoning and missing-capability explanations.
- Scoped permission grants: Task-ID, operation, path and tool bounds enforced
  at Gateway, not inferred from `@Role`; confirm risky operations.
- Module executors: Tester gameplay, Designer level authoring and Developer
  edits, each with explicit capabilities, safety checks and verification.
- Task Thread follow-ups: turns with stable Task ID and separate Run IDs,
  complete provenance, no replay of uncertain write effects and no synthetic
  continuation of a finished Task.
- Follow Live: optional event-driven focus with user control; no automatic
  Editor focus theft as default.

## Manual acceptance checklist

- Dock Task page wide and narrow, create a draft, type `@`, select Tester,
  switch Model/Effort, then back to Agent Defaults.
- Confirm disabled Designer/Developer execution cannot reach Tester.
- Confirm disconnected, model catalog unavailable and unsupported effort
  cases show helpful errors rather than silently starting a task.
- Start an explicitly approved read-only Test Planning Task; verify stored
  Task ID, journal events and result without claiming gameplay validation.
- Check Activity updates from revisions and terminal states after Unity
  reload. No event should imply verified completion unless journal says so.
- Select a Project asset, start a Task, and use Focus in Unity to ping the
  original asset. Verify no Scene load or asset modification.
- Distinguish Unity compile/Console check from human visual and click testing.

**Do not mark Batch 2 fully accepted until manual Editor interaction,
provider/model selection and a real read-only Test Planning turn are tested.**

## Shared Project Knowledge gate

`WorkspaceKnowledgeReadinessService.EnsureTaskReadyAsync` prepares the
complete asset inventory and bounded source-structure index before the
current Codex Test planning runner starts. Future executors must use this
same preflight; Project Knowledge is not owned by @Tester. No runtime
claim can become verified solely by analysis or by completing a planning turn.
See `PROJECT_KNOWLEDGE_DESIGN.md`.
