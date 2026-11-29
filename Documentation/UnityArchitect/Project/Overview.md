---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-11-28T20:40:31.7049750Z"
project_fingerprint: "467d7b5695040772cd46e6ea6f89d6985067d235427177c5c4e299bb51f32756"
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
| Indexed types | 1252 |
| Scene catalog entries | 6 |
| GameFlow phases | 15 |
| Manifest validation records | 235 |
| Public API entries | 4951 |


- Unity: `6000.3.25f1`
- Active build target: `StandaloneOSX`
- Manifest fingerprint: `467d7b5695040772cd46e6ea6f89d6985067d235427177c5c4e299bb51f32756`
- API surface fingerprint: `edfe22349bf01eaff955d3142435be994acebfe34ede4ae4dc7a664502c0ffc2`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
