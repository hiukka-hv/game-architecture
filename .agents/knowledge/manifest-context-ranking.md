---
knowledgeType: reusable-pattern
topics: manifest, context ranking, query
scope: architecture context selection
claimState: mixed
confidence: medium
verifiedAt: 2026-10-14
evidence: recorded deterministic and forward cases; metadata reconciled only, original run date unspecified
freshness: source-bound
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Manifest Context Ranking

## Record authority

Metadata reconciled on 2026-10-14 without rerunning the recorded checks.
The body retains its historical source observations and evidence limits;
wording such as current or verified refers to the recorded context, not today's
working tree. Undated evidence remains undated. Reconcile owning source and
versions before treating a historical implementation claim as current.

## Problem and context

A feature context query initially searched serialized JSON text directly.
Structural field names such as `persistent`, `config`, and `step` then matched
every record containing those fields, even when their values were unrelated.
Generic terms also displaced stronger domain matches and produced oversized
reading lists.

## Invariant

A context pack may recommend where to look, but it must not promote lexical
similarity into a project fact. Verified facts remain unchanged manifest
records; ranking, candidate areas, and reading order remain explicitly labeled
navigation guidance.

## Reusable procedure

1. Normalize Unicode and remove conversational stop words.
2. Search scalar values, not serialized object keys.
3. Separate distinctive domain terms from generic architecture terms.
4. Split camel-case identifiers before matching. Match normal terms only as
   complete tokens; permit compact matching only for declared phrase aliases
   such as `scene catalog -> scenecatalog`.
5. Require at least one distinctive match when the request contains one.
6. Give generic terms only a small supporting weight after a distinctive term
   matched; do not let generic terms become unresolved contract decisions.
7. Use explicit intent gates for optional surfaces. Editor types require an
   Editor/tool/authoring intent, and Runtime Debug types require a
   debug/diagnostics intent.
8. Expand results only through verified relationships already present in the
   manifest, such as phase-to-step type or module-to-type.
   Rank a module owner from its identity fields; do not let dependency names
   compete as if they were the module's own feature identity.
9. Report unmatched distinctive terms so new concepts are not silently mapped
   onto existing
   systems.
10. Bound each category and the final reading list independently.

## Failure modes and boundaries

- Searching JSON keys creates false positives from schema vocabulary.
- Treating all words equally lets `config`, `service`, or `step` dominate the
  feature's actual domain.
- Matching short terms inside identifiers makes words such as `or` appear in
  unrelated names and source lines.
- Broad substring matching makes `local` select `Localization`, and broad
  surface terms make any Save request expand into Editor and Debug work.
- Lexical absence does not prove architectural absence; naming may differ.
- Relationship expansion can still include neighboring implementation that is
  useful for navigation but not owned by the requested feature.
- Scoring a whole module record lets a dependency such as `SaveModule` make
  `RemoteConfigModule` look like a Save owner and displace the direct module.
- Ranking must never decide dependency direction, lifecycle, or scene
  ownership without reading the selected source.

## Validation evidence

The deterministic suite covers camel-case splitting, short-term isolation,
phrase priority, Editor/Debug intent gates, bounded review, and ownership
de-duplication. Forward tests against the live repository verified:

- Scene Catalog authoring selected its runtime catalog and three Editor
  authoring types without selecting `IModuleCatalog`.
- Cloud Save selected Systems, Unity adapter, Persistent, GameFlow, and scene
  evidence without expanding into Editor or Runtime Debug.
- Save Runtime Debug selected Save and Health pages plus Save composition
  without Audio, Application, GameFlow, or scene evidence.

Every case remained unauthorized and returned at most 12 initial paths.

## Project-specific assumptions

The current manifest uses English architecture identifiers and contains direct
module-to-type, phase-to-step, Scene Catalog, and assembly relationships.
Projects with localized identifiers or different schemas need adjusted stop
words and relationship extractors rather than broader fuzzy matching.

## Hypotheses

Current applicability outside the recorded source/version/host is unverified.
Compare the owning implementation and repeat only affected contract or workflow
checks before promoting that applicability. The recorded narrower evidence is
retained; this section does not assert a new cause, fix or runtime result.
