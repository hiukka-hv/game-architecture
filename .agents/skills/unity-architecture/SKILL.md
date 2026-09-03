---
name: unity-architecture
description: Route Unity repository work that needs architecture evidence, project inspection, mutation approval, scene or assembly reasoning, Editor/package authoring, live Unity observation, or proportionate validation. Skip simple answers that need no project evidence or mutation.
---

# Unity Architecture

Codex is the single logic owner. It classifies the task, selects capabilities,
activates bounded specialist responsibilities, owns approval and mutation state,
and integrates the final result. Specialists and external advisors never become
controllers.

Use the smallest route and evidence set that can answer the request accurately.
Do not run the full architecture pipeline for every task.

## Start

1. Read the repository `AGENTS.md` and the nearest nested `AGENTS.md`.
   `.agents/agent-orchestration.json` is the machine-readable routing source;
   load it through the router when deterministic consequences are needed.
2. Locate the Unity project root containing `Assets` and `ProjectSettings`.
3. Normalize a Work Order. A Fast read-only task may keep only goal, scope,
   exclusions, evidence freshness, and validation boundary in context. Use the
   full schema for mutation, live/external access, continuation, or
   stale/conflicting evidence.
4. Choose `fast`, `standard`, or `deep`. Codex performs semantic classification;
   use `scripts/route_work_order.py` only to make the normalized routing and
   permission consequences deterministic.
5. Reuse fresh verified knowledge. Search or call another capability only for
   a missing, stale, conflicting, time-sensitive, or live-state fact.
6. Build one bounded Evidence Pack and pass it between roles. Do not allow each
   role, tool, or worker to rescan the project.

For governance audits or when locating conditional guidance, build the metadata
index before opening references:

```powershell
python .agents/skills/unity-architecture/scripts/validate_governance.py index --compact
```

For the full state machine, approval rules, architecture command reference,
validation matrix, and resume packet, read
[work-order-lifecycle.md](references/work-order-lifecycle.md) when work is
multi-stage, mutating, or continuing from another task.

## Route Capabilities

Prefer, in order of sufficient authority: verified project knowledge, focused
source/assets/configuration, architecture manifest evidence, live Unity
observation, official external documentation, an approved external advisor or
connected service, then human/device evidence.

- Read [capability-routing.md](references/capability-routing.md) before using
  Unity MCP, web research, ChatGPT/external advice, plugins/connectors, or
  device validation.
- Read [specialist-registry.md](references/specialist-registry.md) only when
  responsibility boundaries or independent delegation are genuinely unclear.
- Keep roles inline by default. Only Codex may dispatch; specialists may not
  spawn, call, or hand work to other specialists.
- External AI is advisory. Codex verifies its claims, decides the plan, and
  retains all permission and approval authority.

## Collect Architecture Evidence

Use the generated manifest first only when the decision needs architecture
facts. Load `.agents/unity-architecture.json` and keep its ordered layers aligned
with repository architecture.

```powershell
python .agents/skills/unity-architecture/scripts/query_architecture.py doctor --compact
python .agents/skills/unity-architecture/scripts/query_architecture.py context "request"
python .agents/skills/unity-architecture/scripts/query_architecture.py plan "request"
python .agents/skills/unity-architecture/scripts/query_architecture.py review "request"
```

Use `context` for navigation, `plan` once for an evidence-bounded draft, and
`review` after draft scope acceptance for bounded source lines and hashes.
Treat manifest facts as evidence and candidates as navigation only.

When changing the ranking or bounded-review mechanics themselves, read the
project knowledge on
[manifest context ranking](../../knowledge/manifest-context-ranking.md) and
[bounded source review](../../knowledge/bounded-source-review.md) before editing
their implementation.

Prefer a fresh manifest. If it is stale and refresh depends on the owning Unity
Editor or user, a read-only plan may continue from bounded direct source/assets
when those sources can establish the required facts. Label the stale boundary
and defer conclusions that require generated or live proof. Never ignore actual
compiler, registration, missing-meta, duplicate-GUID, or current-source errors.

## Plan and Approve

State each planned action, its purpose, expected result, dependency, risk, and
validation. Reconcile architecture and authoring rules before proposing
mutation. Read
[unity-authoring-conventions.md](references/unity-authoring-conventions.md)
before creating or editing code, or creating, moving, or renaming files,
folders, assets, types, assemblies, tests, Editor tools, or package content.

For non-trivial C# work, assembly-definition changes, public or protected API
changes, serialized migrations, provider or platform adapters, and refactoring
or cleanup, read [code-engineering.md](references/code-engineering.md). Select
only the checks required by the change shape; the gate does not broaden scope
or replace compilation, Unity, provider, performance, or device evidence.

Keep `mutationAuthorized: false` until Codex has:

1. reviewed bounded current evidence;
2. produced an exact change list with affected assemblies and validation;
3. shown negative scope and manual boundaries;
4. received user approval for each relevant target class.

Observation permission does not authorize local, Unity, external, connection,
installation, or device mutation. Stop and request an updated approval if the
exact list must expand.

## Implement and Validate

Apply only the approved operations and preserve unrelated changes. Never
auto-commit. Inspect the exact diff immediately.

Finish the complete approved filesystem batch and deterministic local checks
before invoking Unity. Use one bridge request for that batch instead of
refreshing or running global validation after each file. The client prints a
compact fail-closed summary by default; request the full result only for
diagnosis. Re-run the bridge only when a failed gate requires a source fix.

Before live Unity validation of externally edited C# or assembly-definition
files, prove that the owning Editor imported the current source. When
`Tools/UnityArchitect.Automation/unity_automation.py` exists, prefer that
filesystem bridge for non-UI import, compiler diagnostics, assembly discovery,
and focused Edit Mode tests. Accept a bridge result only when its token and
canonical source hash match the request, required assemblies are discovered,
and the test count is nonzero. The bridge does not establish scene, Console,
Play Mode, device, visual, or performance facts:

- read Editor readiness and current test or type discovery;
- when external changes are pending or discovery does not reflect the changed
  source, request a non-UI script refresh and compilation, then wait for import
  and domain reload to finish;
- after reload, reconnect as needed and read readiness, Console, and discovery
  again before running tests;
- require the expected changed tests or types to appear in discovery. A passing
  run against a stale assembly or old test count is not validation evidence;
- when architecture inputs changed, refresh the manifest, rerun Doctor, and
  confirm that refresh request and import-marker files were cleaned up.

Run the authoring validator only on the exact approved paths. Pass newly
created paths separately so stricter new-file checks apply:

```powershell
python .agents/skills/unity-architecture/scripts/validate_authoring.py `
  --paths <changed-path> [<changed-path> ...] `
  --new-paths <created-path> [<created-path> ...]
```

Omit `--new-paths` when no file or folder was created. The validator is
read-only and never discovers descendants of a supplied directory. It checks
mechanical evidence only; Codex still owns placement, architecture, semantic
naming, compatibility, and migration decisions.

Validate in proportion to the changed surface:

- always run scope and diff hygiene checks;
- compile every affected assembly for C# or assembly changes;
- run focused tests when present or required by risk;
- verify Unity `.meta` pairs, GUIDs, registrations, and import/live state when
  affected;
- use Play Mode or a device only when lifecycle, rendering, input, timing, or
  platform behavior cannot be established otherwise;
- distinguish verified results, inference, hypotheses, and intentionally
  deferred work.

Before compiling more than one Unity-generated project, read
[unity-generated-project-builds.md](../../knowledge/unity-generated-project-builds.md)
and build affected assemblies sequentially.

Before configuring or invoking a coding provider, read
[agent-runner.md](references/agent-runner.md). A validated proposal or response
hash is eligible for user review; it is never user approval.

## Learn and Continue

Promote knowledge only after validation. Update the existing canonical record
instead of duplicating it, and keep project facts, reusable patterns, and
hypotheses separate. End multi-stage work with a compact Resume Packet so the
next task verifies changed evidence and resumes at the first incomplete stage.

For project knowledge capture, retrieval, decision records, research notes,
incident history, or context resumption, read
[knowledge-capability.md](references/knowledge-capability.md). Query knowledge
metadata before opening record bodies; records with incomplete or unresolved
freshness metadata remain navigation only.

## Validate This Skill

After changing routing, scripts, planning, review, or runner behavior, run:

```powershell
python -m unittest discover `
  -s .agents/skills/unity-architecture/tests `
  -p "test_*.py" -v

python .agents/skills/unity-architecture/scripts/query_architecture.py evaluate

python .agents/skills/unity-architecture/scripts/validate_governance.py check
```

Also validate the skill structure with the available skill validator. The unit
suite uses temporary Unity fixtures and must not depend on the live `Library`
manifest. Use `evaluate --allow-stale` only to diagnose ranking behavior, not as
fresh architecture validation.
