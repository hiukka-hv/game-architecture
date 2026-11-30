---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-11-30T15:15:38.1305310Z"
project_fingerprint: "a120ebdb10a23896f92b7d237fb67b19f8376f5b92f63f74a0709421502349f2"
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
| Assemblies | 140 |
| Composition modules | 68 |
| Indexed types | 1263 |
| Scene catalog entries | 6 |
| GameFlow phases | 15 |
| Manifest validation records | 236 |
| Public API entries | 4913 |


- Unity: `6000.3.25f1`
- Active build target: `StandaloneOSX`
- Manifest fingerprint: `a120ebdb10a23896f92b7d237fb67b19f8376f5b92f63f74a0709421502349f2`
- API surface fingerprint: `0fd987d1bb3bdc31e8abcb574f814697a54b11b6b1c076d0d0b9a9f9424a026a`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
