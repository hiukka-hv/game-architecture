---
document_id: "UA-ADOPTION-NEW-PROJECT"
title: "New Project Setup"
document_type: "adoption"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-08-29T13:46:17.2568461Z"
project_fingerprint: "a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9"
source_scope:
  - "AGENTS.md"
  - "Tools/UnityArchitect.Packaging/README.md"
  - "Assets/UnityArchitect/README.md"
---
# New Project Setup

## Minimum path

1. Install Core and the Unity Bootstrap package plus their declared consumer dependencies.
2. Add only the capability packages required by the game.
3. Create the Game-owned composition/installers and validate the full service graph before build.
4. Configure Persistent services and the GameFlow startup pipeline.
5. Add scene catalog/routes and choose an initial route in Game-owned configuration.
6. Add presentation integrations only when the game uses Localization, MVP, Audio or Haptics.
7. Run first-use validators, compile affected assemblies and verify startup/shutdown in Play Mode.

Packages remain independent: UI base does not hard-depend on Localization, MVP, Audio, Haptics or Game. Providers keep external credentials/platform-console setup explicit.
