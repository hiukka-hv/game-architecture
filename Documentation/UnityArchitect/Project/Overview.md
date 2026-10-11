---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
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
| Assemblies | 137 |
| Composition modules | 88 |
| Indexed types | 1230 |
| Scene catalog entries | 6 |
| GameFlow phases | 15 |
| Manifest validation records | 231 |
| Public API entries | 4381 |


- Unity: `6000.3.25f1`
- Active build target: `Android`
- Manifest fingerprint: `17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba`
- API surface fingerprint: `490dc9630bb0cc48f332ea7a7bdf97cf035b515014fa1288030600a9e64e1cc6`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
