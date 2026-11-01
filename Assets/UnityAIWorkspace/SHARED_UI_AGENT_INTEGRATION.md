# Shared UI and Contextual Agent — Batch D/E

Date: 2026-10-28. Villians-Escape, Unity 6000.3.10f1.

## Implemented

**Workspace → Skills** has Shared & Module Skills plus the preserved Installed / Catalog page. Shared Skill definitions may be linked to multiple modules using the same ID, with explicit per-module assignments. Only Test is currently an operational module. The existing AIPlaytesterData/Skills registry and old Test Chat flags were preserved. The four optional bundled SKILL.md references are project-understanding, prefab-understanding, gameplay-rules and evidence-verification. None is silently assigned to Test.

**Workspace → Project Knowledge → Shared Assets** shows an explicitly built sample index, partial-coverage warning and on-demand AssetDatabase search for Prefab/Scene/Script/ScriptableObject structure, GUID, components and dependency provenance. Historical Test Knowledge/Discovery tabs remain.

**Workspace → Agent** now supports a user-entered Test Planning Goal and a confirmed, read-only planning request. The shared Context Router resolves relevant allowed Skills and fresh asset evidence. The Composer includes bounded descriptions and at most 700 characters of each selected SKILL.md body, verifies the content SHA-256 before inclusion and marks the text UNTRUSTED. Skill selection does not grant tool access, change a file or require a fixed reasoning pipeline. The existing isolated Codex Planning Host, Task Store and approved E1 read-only inspection are reused.

## Acceptance results

- A/B/C common Skills/Knowledge/Context foundation: **30/30 PASS**.
- D/E context and ledger preservation: **14/14 PASS**, 0 Skills chosen from the user's current unbound selection and 8 matched asset facts in the diagnostic task.
- Bundled shared Skills and prompt composition: **13/13 PASS**. A synthetic Test + Design registry shares one Skill ID; altered skill hash is rejected.
- Unity compile successful and no new Console errors in the final verification. Both new diagnostics are manual-only after the first verification.

These checks do **not** prove that a user clicked through the UI or that a live Codex turn used the new context. Those acceptance steps remain open. The earlier E2 live PASS covered the prior read-only planning flow, not this newly added Skill routing.

## Local verification

1. Open Tools → Unity AI Workspace → Open → Workspace → Skills → Shared & Module Skills. Select at least one bundled Skill, e.g. Prefab Understanding, and choose Save Test assignments. This does not affect the old Test Chat.
2. Open Workspace → Project Knowledge → Shared Assets. Search for an Element/prefab and check GUID, components and coverage warnings. Use Build / refresh index when needed.
3. Open Workspace → Agent, connect and sign in to the isolated Planning Host, type a Test planning goal and choose Run read-only Test plan. Confirm before sending. This uses the Codex account but does NOT run gameplay or edit project files.
4. Review Unity Console and UnityAIWorkspaceData/Tasks. Verify task/provider/conversation/turn correlation and that Test ledger and scene have not changed. Do not auto-replay unknown outcomes.
5. Optional manual Diagnostics: Verify Shared UI and Agent Context, Verify Bundled Shared Skills.

## Security and extension

- Tool capability checks are performed by the host; Skill text cannot register a Tool or grant permission.
- No new write-capable or gameplay input executors are registered.
- Shared knowledge is structural source evidence, not verified functionality. Stale assets are excluded until rescanned; task-specific matches supplement the bounded sample.
- A future Design or Optimization module can bind the same Skill ID without duplicating the Skill. Do not create empty module tabs before those modules work.
- Project-specific knowledge, task history and module bindings remain outside exported tool source folders. Bundled shared SKILL.md templates are part of the plugin package.
