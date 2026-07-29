# Mutation Validation Is Not Approval

## Problem and context

A structurally valid change proposal can still be the wrong product or
architecture decision. Allowing a proposal to contain its own approval flag
would collapse validation and authorization into one untrustworthy input.

## Invariant

Static proposal validation may only establish that an exact operation list is
consistent enough to present for review. User approval remains an external
decision, and the validator never applies changes or sets mutation authority.

## Reusable procedure

1. Bind every edit/delete target to a reviewed source hash.
2. Require exact project-relative paths, rationale, line evidence, and focused
   validation for every operation.
3. Reject missing/stale evidence, duplicate paths, traversal, unknown
   extensions, or targets with the wrong existence state.
4. Infer C# assembly ownership and require it in the affected assembly list.
5. Validate newly added assembly references against layer and Editor/runtime
   direction using a project-owned architecture profile. Fail closed when a
   participating assembly has no declared layer.
6. Pair Unity asset creates/deletes with matching `.meta` operations.
   Represent a newly created Unity folder as a create-only directory operation
   paired with a normal file operation for its `.meta`.
7. Require unique lowercase 32-hex GUIDs for created meta files and compare them
   with existing Assets and Packages.
8. Flag deletes for separate destructive approval.
9. Reject any proposal that attempts to approve or authorize itself.
10. Return only `readyForUserReview`; request approval outside the proposal.
11. Return proposal-invalid exit code `4` before stale-manifest code `3`, while
    preserving both facts in the JSON envelope.
12. Bind a coding-provider response to the proposal fingerprint and require
    exactly one generated file for every approved non-meta create/edit path.
13. Derive an approval code from the normalized response. Treat it as an exact
    content fingerprint, never as evidence that the user approved it.
14. Rebuild the run package from fresh evidence before apply, require the exact
    approval code, generate paired meta content inside the runner, and roll back
    every touched file when a write fails.

## Failure modes and boundaries

- Correct hashes do not prove the proposed behavior is correct.
- Assembly ownership for a new C# file depends on its nearest asmdef and must be
  revalidated if the target directory changes.
- Static reference checks cannot detect imports or runtime service resolution
  that are absent from the proposal.
- GUID validation does not replace Unity import and compilation.
- Directory mutations other than creation remain outside the validator's safe
  operation set.
- Approval recorded inside JSON is data supplied by the proposer, not evidence
  of user intent.
- Provider invocation must use an argument array without a shell. Machine-local
  commands and response artifacts must remain ignored and outside canonical
  project configuration.
- Agent application supports create/edit only. Delete, rename, unapproved
  directories, auto-commit, and compilation claims stay outside the runner.

## Validation evidence

An edit proposal and a create proposal with paired meta/GUID passed while
remaining unauthorized. Negative cases rejected self-authorization, a stale
hash, path traversal, a Core-to-Game reference, an unknown assembly layer, and
a missing meta pair. A mock provider then completed the bounded runner workflow
inside a temporary project: extra paths were rejected, an incorrect approval
code applied nothing, and the exact approved response created the script and
paired meta transactionally. Regression tests also verify that an invalid
proposal returns exit code `4` even when the manifest is stale.

## Project-specific assumptions

The allowed layer order follows `.agents/unity-architecture.json` and must
match this repository's `AGENTS.md`; it is no longer embedded in validator
source. Editor/runtime rules remain universal validation policy. Proposal files
are accepted only from stdin or
`.agents/proposals/*.json`; operations are limited to Unity text source/assets
under `Assets` and `Packages`.
