# Unity AI Workspace — Structure and Path Contract

Updated: 2026-10-31. Applies to the Villians-Escape installation and future project-independent packages.

## Canonical implementation layout (approved target)

- `Core/Agents, Capabilities, Context, Evidence, Knowledge, Modules, Permissions, Skills, Tasking`: pure C# contracts and domain rules, independent of Unity APIs.
- `Editor/Presentation/Window, Pages, Components, Styles`: EditorWindow and UI Toolkit only.
- `Editor/Application/Agents, Chat, Tasks, Modules, Skills, Knowledge`: workflows, orchestration and execution decisions; no direct Unity asset mutation.
- `Editor/Infrastructure/Providers`: Codex, Claude, External MCP adapters and their transports.
- `Editor/Infrastructure/Tools`: one trusted Unity Tool Gateway and registered executors.
- `Editor/Infrastructure/Mcp`: local server, authorized clients and remote transports.
- `Editor/Infrastructure/UnityProject`: AssetDatabase source discovery, scene and prefab observations.
- `Editor/Infrastructure/Persistence, Skills`: durable storage and installed Skill discovery.
- `Editor/Migration`: temporary, explicitly invoked GUID-preserving source relocation utility.
- `Runtime`: game runtime integration only, no privileged UnityEditor API.
- `Skills/Shared`: bundled Skill folders with kebab-case names and `SKILL.md`.
- `Documentation`: current implementation map, migration plan and compatibility contracts.

**Physical file relocation completed (2026-10-31):** 80 mapped assets
(79 C# files and 1 USS) were moved using `AssetDatabase.MoveAsset`.
Post-import verification confirmed all 80 original GUIDs; Unity compiled without new errors.
Namespace normalization then changed **81 Editor C# sources** (including the migration utility)
from `AIPlaytester.Editor` to `UnityAIWorkspace.Editor` in one backed-up operation.
The external reference audit inspected 2,090 C# source files outside Workspace and
found no direct references to the legacy namespace or flat Editor source paths.

`Documentation/ImplementationRelocation.v1.json` preserves the exact move map.
Migration menus never run at startup; only explicitly initiated actions execute.
Source backups and reports reside under `UnityAIWorkspaceData/Migrations`.
Mixed-responsibility class extraction and assembly definition boundaries remain future work.

## Stable data paths — do not rename in a source-only refactor

| Path | Purpose | Policy |
|---|---|---|
| `<Project>/UnityAIWorkspaceData/Tasks/Sessions` | Authoritative Task sessions | Preserve IDs, revisions, journals |
| `<Project>/UnityAIWorkspaceData/Chat/conversations.v1.json` | Chat history | Preserve existing schema and location |
| `<Project>/UnityAIWorkspaceData/ProjectKnowledge` | Shared inventory and memory | Preserve GUID/hash provenance |
| `<Project>/UnityAIWorkspaceData/Modules/templates.v2.json` | Module definitions | Preserve schema version |
| `<Project>/UnityAIWorkspaceData/Skills/Installed` | Installed Skills | Preserve IDs and installed content |
| `<Project>/Assets/UnityAIWorkspace/Exchange` | Existing external client exchange protocol | **Compatibility hold:** keep until client protocol migration is verified |
| `<LocalAppData>/UnityAIWorkspace/Planning/<ProjectHash>/CodexHome` | Restricted Codex host | Preserve authentication/profile isolation |
| `<LocalAppData>/UnityAIWorkspace/Planning/<ProjectHash>/ReadOnlyWork` | Codex working directory | Preserve sandbox boundary |

Paths are formed from `WorkspaceStoragePaths` when they are under the Unity project. Do not write runtime state into source, except for the existing compatibility exchange path. The `Exchange` and `Generated` directories under Assets are migration candidates, **not safe to delete** merely because they look generated.

## Naming rules

- Directories for C# subsystems: PascalCase (`Core`, `Editor`, `Capabilities`, `Permissions`).
- C# file names: match their primary public/internal class names, PascalCase.
- C# namespaces: `UnityAIWorkspace.Core.*` for engine-independent contracts and `UnityAIWorkspace.Editor` for Unity Editor integration. Use finer namespaces only with a reviewed cross-file migration.
- Skills: kebab-case directory, mandatory `SKILL.md`.
- Asset paths: Unity-relative `Assets/...` with exact capitalization.
- Durable record names and user preferences: do not rename without versioned migration and rollback.
- IDs (Tool, capability, Module, Skill, session): stable identifiers, not display names or folder names.

## Refactor safety requirements

1. Read source and existing .meta GUID before changing a file or moving a folder.
2. Change path constants first; migrate external clients and stored paths only with versioned read/write adapters.
3. Refuse unsupported Tool risks; an approved Task plan is not a blanket filesystem/Editor/CLI grant.
4. Keep the Codex restricted profile unchanged until a reviewed write-capable execution mode exists.
5. After any actual code change, check Unity compilation and new Console errors. A clean compile does not verify Chat, Task, or gameplay.
6. Do not auto-delete old data, .meta files, Exchange logs, backups or deprecated docs until their consumers are proven absent.

## Current implementation boundary

Current state: capability and permission contracts, responsibility-based Editor folders, namespace normalization, and core path consolidation are applied. Persisted data paths remain unchanged. It does **not** enable Unity writes, CLI execution, Play Mode actions, additional provider privileges, or runtime test automation.
