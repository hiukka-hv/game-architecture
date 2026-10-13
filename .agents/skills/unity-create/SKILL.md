---
name: unity-create
description: Build new Unity modules, features, providers or tools within approved scope; reuse existing owners.
---

# Unity Create

Implement a requested new capability, not a speculative framework. Read
repository and applicable nested AGENTS instructions. Reuse the approved design
and current context; do not repeat a full review before ordinary authoring.

## Establish the smallest complete addition

Inspect the existing owner, contracts, consumers, configuration and composition.
If the capability already exists, extend it rather than creating a second owner.
Use [project context](../unity-project-context/SKILL.md) only for missing evidence.
Read [ARCHITECTURE.md](../../../ARCHITECTURE.md) before module/feature design or
ownership changes. If a material design choice remains unresolved, use
[design](../unity-design/SKILL.md) for that choice; do not redesign an approved plan.

Define the user workflow and acceptance observation, including relevant failure,
recovery, cancellation and cleanup. Identify the actual consumer and shortest
setup path. Do not add an interface, assembly, Editor window or Runtime Debug
page merely because a module is new.

## Author within the approved boundary

Read the shared [authoring standard](../unity-architecture/references/unity-authoring-conventions.md)
and [Work Order lifecycle](../unity-architecture/references/work-order-lifecycle.md).
List exact files/actions, assemblies, compatibility obligations and checks;
bind the router fingerprint to approval before mutation. A scaffold preview
does not authorize file creation or installation. Preserve unrelated changes.

Read only the additional guidance triggered by this addition:

- Non-trivial C#, API, assembly or provider work:
  [engineering gate](../unity-architecture/references/code-engineering.md).
- Non-trivial Editor tooling:
  [Editor standard](../../knowledge/editor-authoring-workflow-standard.md).
- Genre/starter or consumer extension:
  [genre ownership](../../knowledge/genre-template-extension-architecture.md).

Use existing generators/templates when suitable, inspect their proposed output
and keep every created resource in approved scope. Complete composition,
registration, configuration, metadata and supported failure paths; avoid stubs
or silent no-ops masquerading as a working feature. Optional providers must not
force unrelated consumers to install an SDK. External credentials/setup remain
explicit requirements, not local authoring success.

## Verify and hand off

Use [verification](../unity-verify/SKILL.md) for proportionate checks against the
same acceptance observation. Do not expand permission to Unity or provider work
because compilation is insufficient; retain the missing gate explicitly.
Update the owning operational guide when setup or behavior changed within scope.

Report what was added, how it is composed/used, automated results, workflow
evidence and remaining setup. Module completion follows the shared
[public API standard](../../knowledge/public-api-verification-standard.md), not
file creation or a passing compiler alone. Do not auto-commit or publish.
