---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-10-13T13:53:56.4441101Z"
project_fingerprint: "a82da5b2fd868f366fcea743e15afbf093f78bbd1f3311f626b5659fc731ba29"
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
| Public API entries | 4951 |


- Unity: `6000.3.12f1`
- Active build target: `Android`
- Manifest fingerprint: `a82da5b2fd868f366fcea743e15afbf093f78bbd1f3311f626b5659fc731ba29`
- API surface fingerprint: `edfe22349bf01eaff955d3142435be994acebfe34ede4ae4dc7a664502c0ffc2`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
