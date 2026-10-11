---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-10-11T17:43:14.1110060Z"
project_fingerprint: "030550025a001cdbec2779b89d0eabdd0bc4cc4f9b558f66d7b7a6716f2808c6"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - ".agents/unity-architecture.json"
  - "AGENTS.md"
---
# Project Overview

Unity Architect là reusable, production-oriented Unity architecture. Source được tổ chức theo Core, Systems, Unity platform adapters, GameFlow và Game-owned composition.

## Current snapshot

| Metric | Value |
|---|---:|
| Assemblies | 138 |
| Composition modules | 88 |
| Indexed types | 1233 |
| Scene catalog entries | 6 |
| GameFlow phases | 15 |
| Manifest validation records | 232 |
| Public API entries | 4398 |


- Unity: `6000.3.25f1`
- Active build target: `Android`
- Manifest fingerprint: `030550025a001cdbec2779b89d0eabdd0bc4cc4f9b558f66d7b7a6716f2808c6`
- API surface fingerprint: `f49505a6314bc73a65c1ffa604e879fc10628f31c3071462108750e8290fa309`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
