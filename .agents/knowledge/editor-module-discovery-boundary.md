---
knowledgeType: reusable-pattern
topics: editor, module discovery, manifest
scope: Unity architecture exporter discovery
claimState: mixed
confidence: medium
verifiedAt: 2026-10-14
evidence: recorded schema-4 export observation; metadata reconciled only, original run date unspecified
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Editor Module Discovery Boundary

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Problem and context

Architecture manifest export discovers module types through reflection. Some
valid modules are Unity component installers, such as
`UnitySceneServiceInstaller : MonoBehaviour, IModule`. Constructing a discovered
type with `Activator.CreateInstance` therefore produced Unity's
`MonoBehaviour using new` warning and did not represent a valid scene instance.

## Invariant

Editor discovery may inspect metadata for any module type, but it must never
instantiate a type derived from `UnityEngine.Object`. Scene-owned modules require
a real serialized scene instance; hierarchy order is not a substitute for
declared dependencies.

## Reusable procedure

1. Discover candidate types without constructing them.
2. Record type, assembly, source, base type, interfaces, and categories from
   reflection or `MonoScript` metadata.
3. If a type derives from `UnityEngine.Object`, report that dependency details
   require a scene instance and stop before construction.
4. Instantiate only plain managed module types whose constructors are part of
   their supported discovery contract.
5. Bump the manifest schema whenever cached semantics change, then regenerate
   and rerun focused queries.

## Failure modes and boundaries

- `Activator.CreateInstance` is not a valid way to inspect `MonoBehaviour` or
  `ScriptableObject` runtime state.
- A script reference proves that a type participates in an asset dependency; it
  does not prove component count, hierarchy placement, active state, or runtime
  readiness.
- Constructor execution can have side effects even for plain managed types.
  Prefer static metadata when dependency declarations can be exposed without an
  instance.

## Validation evidence

Schema 4 export completed without constructing `UnityEngine.Object` module
types and with zero architecture validation issues. The repository query returned
`UnitySceneServiceInstaller` as an abstract `MonoBehaviour` module from its
source file while the manifest remained fresh.

## Project-specific assumptions

The current manifest is generated in the Unity Editor and stored under
`Library/UnityArchitect/Architecture`. Other projects may use a different cache
location or a dependency declaration that never requires module construction.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
