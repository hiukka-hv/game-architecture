---
document_id: "UA-TOOLS-EDITOR"
title: "Editor Tools"
document_type: "tool-index"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
---
# Editor Tools

This index contains literal project-authored `MenuItem` paths discoverable from current source. Menu paths defined only through constants require the owning module README or Inspector to discover.

| Menu path | Source |
|---|---|
| `Tools/Unity Architect/Advertising/Manager` | `Assets/UnityArchitect/Modules/Advertising/Editor/AdvertisingManagerWindow.cs` |
| `Tools/Unity Architect/Architecture Dashboard` | `Assets/Game/Editor/Architecture/ArchitectureDashboardWindow.cs` |
| `Tools/Unity Architect/Architecture/Export Manifest` | `Assets/Game/Editor/Architecture/ArchitectureManifestExporter.cs` |
| `Tools/Unity Architect/Audio/Audio Manager` | `Assets/UnityArchitect/Modules/Audio/Editor/AudioManagerWindow.cs` |
| `Tools/Unity Architect/Localization/Localization Manager` | `Assets/UnityArchitect/Modules/Localization/Editor/LocalizationManagerWindow.cs` |
| `Tools/Unity Architect/Localization/Migrate Existing UI` | `Assets/UnityArchitect/Modules/PresentationLocalizationUGUI/Editor/LocalizationMigrationWindow.cs` |
| `Tools/Unity Architect/Optimizer` | `Assets/UnityArchitect/Modules/Optimization/Editor/UI/OptimizerWindow.cs` |
| `Tools/Unity Architect/Package Setup` | `Assets/UnityArchitect/Foundation/Core/Editor/PackageManagement/UnityArchitectPackageSetupWindow.cs` |
| `Tools/Unity Architect/Player Progress/Player Progress Manager` | `Assets/Game/Editor/PlayerProgress/PlayerProgressManagerWindow.cs` |
| `Tools/Unity Architect/Privacy/Manager` | `Assets/UnityArchitect/Modules/Privacy/Editor/PrivacyManagerWindow.cs` |
| `Tools/Unity Architect/Save/Save Manager` | `Assets/UnityArchitect/Modules/Save/Editor/SaveManagerWindow.cs` |
| `Tools/Unity Architect/Scenes/Play Catalog Scenes Through Bootstrap` | `Assets/UnityArchitect/Modules/Scene/Editor/SceneCatalogEditorUtility.cs` |
| `Tools/Unity Architect/Scenes/Scene Catalog` | `Assets/UnityArchitect/Modules/Scene/Editor/SceneCatalogWindow.cs` |
| `Tools/Unity Architect/Settings/Settings Manager` | `Assets/Game/Editor/Settings/SettingsManagerWindow.cs` |
| `Tools/Unity Architect/Startup/Startup Settings` | `Assets/Game/Editor/Startup/StartupSettingsWindow.cs` |
| `Tools/Unity Architect/Synchronize Agent Instructions` | `Assets/UnityArchitect/Foundation/Core/Editor/AgentInstructions/UnityArchitectAgentInstructionsInstaller.cs` |


Editor tools author assets/configuration and cross-asset setup. Runtime device interaction belongs in Runtime Debug. Mutating operations must be idempotent, Undo-aware and disabled during Play Mode when they can race runtime state.
