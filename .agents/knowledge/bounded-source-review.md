---
knowledgeType: reusable-pattern
topics: source review, bounded evidence, security
scope: architecture source-review query
claimState: mixed
confidence: medium
verifiedAt: 2026-10-14
evidence: recorded bounded packets and rejection cases; metadata reconciled only, original run date unspecified
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Bounded Source Review

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Problem and context

A manifest can miss behavior expressed inside method signatures and bodies. For
example, the architecture index did not match `cancellation`, while focused
source evidence showed `CancellationToken` and cancellation forwarding in the
relevant GameFlow step. Reading every recommended file in full would recover
that evidence but reintroduce high token cost and increase the chance of
exposing unrelated values.

## Invariant

Source review may promote a claim only to “verified source occurrence” with an
exact path, line, and content hash. A bounded snippet is not proof of complete
runtime behavior, ownership, or lifecycle correctness and never authorizes a
mutation.

## Reusable procedure

1. Accept paths only from an evidence-gated plan.
2. Normalize project-relative paths and allow only explicit source roots and
   text extensions.
3. Resolve the final path and reject traversal, symlink escape, generated
   folders, oversized files, missing files, and binary content.
4. Search distinctive terms rather than generic schema vocabulary.
   Exclude C# authoring metadata such as `CreateAssetMenu.menuName` from
   runtime semantic matches.
5. Extract declarations, lifecycle signatures, matched lines, and minimal
   surrounding context with exact line numbers.
6. Redact sensitive-looking lines without redacting ordinary cancellation
   tokens.
7. Record SHA-256 for every reviewed file so later proposals can detect stale
   evidence.
8. Reconcile manifest-unmatched terms with source occurrences, but keep semantic
   interpretation as a decision gate.
9. Return an empty mutation operation list.

## Failure modes and boundaries

- A lexical match in source does not prove the requested contract is fully
  implemented.
- Editor-facing labels can reuse runtime vocabulary and create false matches;
  filter only known metadata fields and retain declarations and lifecycle
  evidence from the same file.
- Reading serialized scenes in full can be expensive and reveal unrelated
  configuration; enforce byte and line limits.
- Hashes identify reviewed content but do not replace compilation or runtime
  validation.
- Secret detection may produce false positives or miss unusual naming; keep the
  allowlist narrow and never treat snippets as a secret-scanning solution.
- Candidate files can change after review; compare hashes before using their
  evidence in a mutation proposal.

## Validation evidence

Three feature requests produced read-only packets of at most eight files and
twelve evidence lines per file. Path traversal, absolute paths, generated
folders, and disallowed extensions were rejected. An API-key-shaped line was
redacted while `CancellationToken` remained visible. Source reconciliation
found cancellation evidence and kept Remote Config terms unresolved. A Remote
Config dry run also verified that `CreateAssetMenu.menuName` no longer counts
as Menu runtime evidence.

## Project-specific assumptions

The current project stores reviewable architecture source under `Assets` and
`Packages`, and its relevant text formats are C#, asmdef/asmref, JSON, Markdown,
and Unity YAML assets/scenes. Projects with other roots or formats must adjust
the allowlist explicitly.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
