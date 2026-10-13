---
name: unity-project-context
description: Orient new Unity users, locate owners or resume context; no unsolicited audit or implementation.
---

# Unity Project Context

Return the smallest source-grounded context needed for the user's question or
next authorized step. This skill gathers evidence; it does not grant mutation,
run Unity, create a review campaign or select a new product priority.

## Find the relevant owner

1. Read repository and nearest applicable AGENTS instructions. Reuse already
   read guidance and evidence while its inputs remain unchanged.
2. Establish the question, scope and missing fact. For continuation, start from
   the owning plan/checkpoint and current diff. Preserve approvals, deferred
   defects and exclusions; historical pending requests are not active work.
3. Use path/type search to find the owner, then read its focused source, README,
   configuration and consumers as needed. For a repository-wide question, map
   major roots, entry points and assembly relationships before narrowing.
4. Distinguish observed source/assets, generated evidence, recorded decisions
   and hypotheses. An architecture target is not implementation status; a
   serialized reference is not proof of runtime readiness.
5. Stop when the question has sufficient evidence. If evidence is missing,
   name the missing fact and its consequence instead of expanding the scan
   automatically or presenting a lexical match as a verified owner.

## Choose evidence tools, not a mandatory pipeline

For a first-use request or an unfamiliar checkout, read the
[agent getting-started guide](../../../Documentation/AgentGettingStarted.md).
Distinguish source and consumer using actual markers and local instructions;
mixed evidence remains uncertain. Assess only task-relevant capabilities with
read-only local evidence. Tool presence is not permission or proof of readiness.
Return a short map, usable/unverified capabilities and one next action. Do not
repeat onboarding for a narrow question with current context, install tools,
open Unity or inspect secrets to fill a capability checklist. A consumer missing
the source checkout's scripts needs its own available workflow, not invented paths.

Commands below run from the repository root. Existing tools remain under
`unity-architecture`; do not copy them into this skill.

- For a narrow source question, use bounded `rg` and file reads directly.
- For knowledge retrieval or governance navigation, follow
  [knowledge retrieval](../unity-architecture/references/knowledge-capability.md).
  Query metadata first and open only matching records, not machine snapshots.
- When manifest relationships materially help, read `.agents/unity-architecture.json`
  and use the existing query tool's `context "request"` command. Use
  `doctor --compact` only when manifest freshness or
  integrity matters to the conclusion. Do not run all query commands by default.
- A stale manifest can be replaced by sufficient bounded current source for a
  read-only answer. Disclose the missing generated/live proof; do not silently
  refresh Unity or hide known compiler, registration or reference failures.
- For conflicting evidence or multi-stage continuation, use the shared
  [Work Order lifecycle](../unity-architecture/references/work-order-lifecycle.md).
  Live/external evidence needs the applicable permissions and
  [capability guidance](../unity-architecture/references/capability-routing.md).

## Handoff

Answer with relevant owners/paths, the requested flow or relationship, evidence
freshness and unresolved facts. A short question may need only a short answer.
For continuation, retain the first incomplete step and its acceptance boundary;
do not repeat intake or request unchanged approval.

Pass this same context to a requested review, design or implementation. Do not
automatically load another skill merely because it could do more work. If the
user asks to evaluate correctness, use the review workflow; if they ask to
choose a future structure, use design. Context alone claims neither outcome.
