# Unity AI Workspace — implementation relocation v1

Status: **applied and GUID-verified 2026-10-31**. Exact source inventory: 80 files (79 C# + 1 stylesheet).
The physical move is executed **only on explicit user action**, through Unity Editor:
Tools > Unity AI Workspace > Migration > Review Implementation Structure, then Apply Implementation Structure.

The migration preflights 80 original GUIDs and uses AssetDatabase.MoveAsset to preserve .meta metadata. The first run detected one move while AssetDatabase updates were deferred; the reconciled migration subsequently completed all 80 moves and verified their post-import GUIDs. A second, backed-up batch normalized 81 Editor C# source namespaces to UnityAIWorkspace.Editor. Reports and backups are saved under UnityAIWorkspaceData/Migrations. No automatic migration occurs at startup.

## Boundaries
- Core stays engine-independent under Assets/UnityAIWorkspace/Core.
- Editor/Presentation owns UI.
- Editor/Application owns Agent/Task/Chat workflows.
- Editor/Infrastructure owns Providers, UnityTools, MCP and file persistence.
- Runtime contains only runtime components.
- Skills/Shared keeps kebab-case Skill folders.
- Exchange, Generated, ExternalRunner, historical JSON and Codex isolated state are untouched.

The stylesheet path is resolved through WorkspaceStoragePaths before and after the move.
After both phases, Unity is no longer compiling and no new C# errors were captured. The external audit inspected 2,090 C# files outside Workspace and found no direct legacy namespace or flat Editor path references. Live UI interactions, Task/Chat workflows, and gameplay tests have not been performed and remain for later acceptance.

## Folder counts
- Presentation/Window: 1
- Presentation/Pages/Agent: 4
- Presentation/Pages/Chat: 4
- Presentation/Pages/Tasks: 4
- Presentation/Pages/Modules: 1
- Presentation/Pages/Knowledge: 2
- Presentation/Pages/Skills: 1
- Presentation/Pages/Connections: 1
- Presentation/Components: 4
- Presentation/Styles: 1
- Application/Agents: 7
- Application/Chat: 3
- Application/Tasks: 4
- Application/Modules: 1
- Application/Skills: 1
- Application/Knowledge: 3
- Infrastructure/Providers/Codex: 8
- Infrastructure/Providers/Claude: 2
- Infrastructure/Providers/ExternalMcp: 3
- Infrastructure/Providers/Registry: 1
- Infrastructure/Mcp/Server: 4
- Infrastructure/Mcp/Clients: 2
- Infrastructure/Mcp/Remote: 5
- Infrastructure/Tools: 1
- Infrastructure/UnityProject: 6
- Infrastructure/Persistence: 4
- Infrastructure/Skills: 2

## Compatibility and risks
Some current project references use physical paths, particularly stylesheet loading,
source discovery filtering and the Exchange/Generated protocols. The migration moves
only the exact files in ImplementationRelocation.v1.json. Those protocol/data paths
are intentionally stable. No arbitrary code execution, file deletion, asset mutation
outside the workspace or Agent privilege elevation is requested.
