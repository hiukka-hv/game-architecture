---
document_id: "UA-PROJECT-OVERVIEW"
title: "Project Overview"
document_type: "overview"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "current-manifest-snapshot"
last_verified_at: "2026-08-29T13:46:17.2568461Z"
project_fingerprint: "a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9"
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
| Assemblies | 121 |
| Composition modules | 81 |
| Indexed types | 907 |
| Scene catalog entries | 6 |
| GameFlow phases | 13 |
| Manifest validation records | 204 |
| Public API entries | 3927 |


- Unity: `6000.3.12f1`
- Active build target: `Android`
- Manifest fingerprint: `a652b6aaf7db5ff7c0aeee46d5eba499517a2c4436674245812cc13bdd58f2e9`
- API surface fingerprint: `aa5d742f2e07eda565af26db867d19e189c1e068e25e050616a5f515491df372`

## Architectural direction

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Bootstrap constructs the application and starts GameFlow. Persistent owns shared services across routes. Presentation owns presentation-scoped infrastructure. Game owns final composition, feature installers, presenters and content policy.
