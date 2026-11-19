---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-11-19T19:10:24.1227590Z"
project_fingerprint: "08fae4e4ce4eb21497c9154af602a1e115a09c73a6a05804a98fc61a085f7d47"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - ".agents/unity-architecture.json"
  - "AGENTS.md"
---
# Project Overview

Unity Architect is a reusable, production-oriented Unity architecture. Source is organized into Core, Systems, Unity platform adapters, GameFlow and Game-owned composition.

## Current snapshot

| Metric | Value |
|---|---:|
| Assemblies | 138 |
| Composition modules | 88 |
| Indexed types | 1235 |
| Scene catalog entries | 6 |
| GameFlow phases | 15 |
| Manifest validation records | 232 |
| Public API entries | 4951 |


- Unity: `6000.3.12f1`
- Active build target: `Android`
- Manifest fingerprint: `08fae4e4ce4eb21497c9154af602a1e115a09c73a6a05804a98fc61a085f7d47`
- API surface fingerprint: `edfe22349bf01eaff955d3142435be994acebfe34ede4ae4dc7a664502c0ffc2`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
