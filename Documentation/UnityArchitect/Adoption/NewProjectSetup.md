---
document_id: "UA-ADOPTION-NEW-PROJECT"
title: "New Project Setup"
document_type: "adoption"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-28T13:45:03.3712790Z"
project_fingerprint: "6dc4a987f2a05cdfe995d22985cffc8be7ada379faf1c350529e119a710b26cb"
source_scope:
  - "AGENTS.md"
  - "Tools/UnityArchitect.Packaging/README.md"
  - "Assets/UnityArchitect/README.md"
---
# New Project Setup

## Run this repository

1. Open the repository root in the Unity version pinned in
   `ProjectSettings/ProjectVersion.txt`. Let Package Manager resolve the existing
   manifest and wait for compilation to finish.
2. Open `Assets/Game/Scenes/Application/Bootstrap.unity`. Check the Game-owned
   runtime configuration and the service configurations under
   `Assets/Game/Configs/Services`; keep test environments separate from production.
3. Enter Play Mode from Bootstrap. The configured GameFlow pipeline should load
   Persistent services and reach the initial application route. Stop Play Mode
   to verify shutdown; report the first failed startup step if it cannot proceed.
4. Use the owning module README for external providers. Unity Hub sign-in alone
   does not configure provider credentials, project environments or cloud access.
   Do not reset user data as an onboarding step.

## Adopt packages in a different project

This is a separate composition task; copying the sample Bootstrap scene does
not establish that all required packages and provider assets exist.

1. Read `Tools/UnityArchitect.Packaging/README.md` and choose published/exported
   packages with their declared dependencies. Install Core and the Unity Bootstrap package plus their declared consumer dependencies.
2. Add only the capability packages required by the game.
3. Create the Game-owned composition/installers and validate the full service graph before build.
4. Configure Persistent services and the GameFlow startup pipeline.
5. Add scene catalog/routes and choose an initial route in Game-owned configuration.
6. Add presentation integrations only when the game uses Localization, MVP, Audio or Haptics.
7. Run first-use validators, compile affected assemblies and verify startup/shutdown in Play Mode.

Expected acceptance: the new consumer compiles, its configured initial route
loads, shutdown releases its owned services, and missing optional providers have
an explicit supported outcome. Package installation alone does not prove this.

Packages remain independent: UI base does not hard-depend on Localization, MVP, Audio, Haptics or Game. Providers keep external credentials/platform-console setup explicit.
