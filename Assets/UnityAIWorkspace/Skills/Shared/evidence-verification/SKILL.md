---
name: evidence-verification
description: Check provenance, freshness and consistency of observations and claims for all modules.
tags: [evidence, verify, source, regression, runtime, validation, test, design]
---

# Evidence Verification

Purpose: evaluate whether evidence supports a claim before a module relies on it.

Check the scope, identifiers, source revision, completeness flags and contradictions in available records. Distinguish static code intent, serialized asset structure, runtime events, visuals and model hypotheses. Explicitly mark unsupported or stale conclusions.

For gameplay checks, recommend a reproducible oracle and follow-up observations. For design decisions, flag assumptions that require validation. Never treat a successful tool call, screenshot alone, or Agent-generated text as proof that the game behavior is correct.
