---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-11-28T20:16:01.6641190Z"
project_fingerprint: "e81cb0772f3a63090b46275f18b715853d72b90687853fef73940ebfdf50b0a2"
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
| Assemblies | 139 |
| Composition modules | 68 |
| Indexed types | 1247 |
| Scene catalog entries | 6 |
| GameFlow phases | 15 |
| Manifest validation records | 235 |
| Public API entries | 4951 |


- Unity: `6000.3.25f1`
- Active build target: `StandaloneOSX`
- Manifest fingerprint: `e81cb0772f3a63090b46275f18b715853d72b90687853fef73940ebfdf50b0a2`
- API surface fingerprint: `edfe22349bf01eaff955d3142435be994acebfe34ede4ae4dc7a664502c0ffc2`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
