# Evidence-Gated Feature Planning

## Problem and context

An architecture manifest can locate relevant code without proving the exact
owner, lifecycle, dependency direction, or files a new feature should mutate.
Turning a lexical context pack directly into an implementation plan would
silently promote navigation candidates into architectural decisions.

## Invariant

A machine-generated draft may organize verified evidence and identify decisions
that remain, but it cannot authorize repository mutation. Exact edits require
targeted source review followed by an explicit user-approved change list.

## Reusable procedure

1. Run an architecture doctor and resolve missing/stale manifest, profile,
   exporter, schema, or layer coverage failures.
2. Build a bounded context pack from a fresh manifest.
3. Separate verified facts from ownership and impact candidates.
4. Classify explicit workflow intent before ranking manifest evidence. Treat
   negative scope such as `no Runtime Debug page` as a hard exclusion.
5. Report unmatched concepts as requiring contract and source review, not as
   proof that the capability is absent.
6. Derive workstreams, risks, and validation needs from evidenced areas.
7. For Editor work, include nearby indexed Editor conventions even when their
   feature names differ from the requested runtime/config owner.
8. Return existing files to inspect and candidate directories, but leave the
   mutation list empty.
9. Require gates for source review, dependency direction when multiple
   assemblies participate, and explicit mutation approval.
10. Replace candidates with exact decisions only after reading the selected
   source.
11. Scaffold a proposal from reviewed hashes and inferred assemblies, but leave
   its operations empty until an agent interprets the evidence.
12. When the workflow shape is deterministic, design a non-authorizing proposal
    with exact paths, paired Unity meta operations, content requirements, and
    affected assemblies inferred only from proposed operations.
13. Validate the implemented result independently; a plan is not build
    evidence.
14. Keep project-owned evaluation scenarios for recurring feature shapes and
    fail when required paths/workstreams disappear or forbidden ones return.

## Failure modes and boundaries

- Nearby names do not prove feature ownership.
- An unmatched term may already be supported by behavior not represented in
  the manifest.
- A candidate directory is not permission to create a file there.
- A referenced scene or GameFlow phase does not prove hierarchy, active state,
  runtime readiness, or the correct insertion point.
- Validation suggestions must be narrowed after the affected assemblies and
  lifecycle paths are confirmed.
- A proposal scaffold reduces repeated transcription; it cannot choose the
  behavior or operation list.
- A designed proposal can choose deterministic ownership and file operations,
  but it does not generate source code or prove semantic completeness.
- A negative scope constraint must not be treated as positive keyword intent.
- Evaluation scenarios measure routing regressions, not runtime correctness.

## Validation evidence

The deterministic suite covers the complete evidence-gated workflow.
Project-owned scenarios cover Scene Catalog authoring, Cloud Save startup, Save
Runtime Debug, Remote Config Editor authoring, Startup Settings authoring, and
Menu-to-gameplay navigation. The live Remote Config Editor forward-test selected
the runtime owner plus three existing Editor conventions, excluded Runtime Debug
and module lifecycle work, and produced a valid two-operation proposal for an
Editor script and paired meta. Only
`UnityArchitect.Game.Editor` was declared affected; mutation remained
unauthorized.

## Project-specific assumptions

This repository requires discussion and approval before edits and follows the
layer direction declared in `AGENTS.md`. Projects with a different approval
model or layer graph must replace those gates explicitly rather than reuse them
unchanged.
