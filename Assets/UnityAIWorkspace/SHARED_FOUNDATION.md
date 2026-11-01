# Unity AI Workspace — Shared Foundation A/B/C

**Date:** 2026-10-28. **Project:** Villians-Escape, Unity 6000.3.10f1.
**Verification:** 30/30 synthetic + real AssetDatabase checks PASS. Sampled 220 of 7,172 candidate assets, explicitly partial. Unity compiled after final fixes, no new errors.

## Boundaries

Shared infrastructure supports multiple modules without copying skills or knowledge. A Tool is an executable capability, a Skill is guidance/metadata, and Knowledge is source-grounded project evidence. Agent/Module select methods; only the host permission gateway grants action rights.

**A — Shared Skills:** `Core/Skills/WorkspaceSharedSkillRegistry` validates stable IDs, explicit per-module bindings, enabled status and required tool capabilities. `Editor/WorkspaceSharedSkillCatalog` reads existing `AIPlaytesterData/Skills` without modifying it. It reads optional flat frontmatter `tags`, `required-tools` and `supported-modules`. New per-module bindings persist separately at `UnityAIWorkspaceData/Skills/module-bindings.json`. The legacy enabled Skills remain effective for `playtest` unless it receives an explicit new binding; a future module does not inherit Test's legacy Skills automatically. The same Skill ID can be bound by Test and Design. The Design module was simulated in tests; it is not installed.

**B — Project Intelligence:** `Editor/WorkspaceProjectIntelligence` indexes selected Scenes, Prefabs, scripts and ScriptableObjects using GUID, dependency hash, serialized component type names and linked assets. Data are saved outside Assets at `UnityAIWorkspaceData/ProjectKnowledge/asset-index-v1.json` with atomic replacement/backup. It samples across asset types to avoid alphabetical bias. `FindRelevant(taskText)` searches actual AssetDatabase names on demand, so a specifically mentioned prefab need not be in the 220-record sample. A changed/removed asset is excluded from cached results until refreshed. This is STRUCTURAL evidence, not proof of gameplay behavior, source semantics or runtime correctness.

**C — Context Routing:** `Core/Context/WorkspaceTaskContextRouter` filters eligible Skills, scores task relevance and retrieves bounded fact evidence. `Editor/WorkspaceTaskContextService` merges current cached and task-targeted facts and limits context size. It labels asset content UNTRUSTED PROJECT EVIDENCE, never grants Tool permissions, and does not force the Agent through a preset reasoning pipeline. It does not yet load Skill bodies into live Codex task turns; provider integration is separate.

## Diagnostics

Manual Unity Editor menus:
- `Tools > Unity AI Workspace > Diagnostics > Verify Shared Foundation` — 30 checks including simulated Test/Design sharing, capability denial, context limits and real asset lookup.
- `Build Shared Project Index` — explicit bounded metadata-only scan.
- `Preview Shared Context` — metadata preview, no Codex model call.

There is no auto-run diagnostics hook. The current Test conversation, ledger, old installed Skills, scenes and gameplay actions were not changed. No project-specific level/prefab names or behavioral rules are hardcoded.

## Next accepted milestones

**D — Workspace UI:** shared Skill catalog, per-module binding controls, searchable Project Knowledge, coverage/stale indicators. **E — Agent integration:** validated provider-specific Skill activation and context consumption, with explicit auth/security boundaries. Expand Knowledge with source-derived hypotheses and runtime verification separately. Keep project knowledge and skills configuration outside exported tool sources and ensure the package imports cleanly to new projects.

## D/E: Shared Skills UI and contextual Agent planning (2026-10-28)

Workspace > Skills now has Shared & Module Skills and the preserved Installed / Catalog view. Four optional bundled methods are included: project-understanding, prefab-understanding, gameplay-rules, evidence-verification. Users explicitly assign them to Test Planning; existing Test Chat settings are unchanged. Workspace > Project Knowledge > Shared Assets searches current metadata with GUID/dependency evidence, separate from the historical Test ledger. Workspace > Agent has a Goal input and a user-confirmed Run read-only Test plan button. The existing isolated Codex Planning Host uses bounded task-relevant Skill methods and asset facts without new tool authority or an enforced AI workflow.

D/E diagnostics: 14/14 contextual integration checks PASS, 13/13 bundled Skill sharing/integrity checks PASS. A/B/C 30/30 PASS. Live Codex with the new selected Skill context and real GUI click-through are NOT yet verified. See SHARED_UI_AGENT_INTEGRATION.md.
