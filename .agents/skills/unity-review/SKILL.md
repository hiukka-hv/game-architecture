---
name: unity-review
description: Evaluate Unity correctness, defects or readiness with evidence; no automatic repairs or redesign.
---

# Unity Review

Evaluate the requested system as it exists. Reuse available context; read
[project context](../unity-project-context/SKILL.md) only when ownership or
evidence discovery is missing. A review-only request does not authorize fixes,
new tests, saved reports, Unity actions or external writes.

## Establish the review boundary

Read repository and applicable nested AGENTS instructions. Respect requested
scope: a full-repository review is not limited to the current diff, while a
focused review must not become a full audit without a reason. State exclusions
and unavailable evidence. Inspect structure and relevant entry/composition
points before judging individual methods.

Read [ARCHITECTURE.md](../../../ARCHITECTURE.md) when judging architecture,
dependency direction, lifecycle or ownership. It is the approved target, not
proof that source complies. Use module READMEs and actual callers to establish
the supported contract. Load the shared Editor or lifecycle guidance only for
affected surfaces; do not repeat their rules in this skill.

## Review by consequences

- Trace supported workflows through ownership, initialization, state mutation,
  callbacks, cancellation, cleanup and failure recovery where relevant.
- Verify important claims against the owning source and consumers. A search
  hit, interface count or large file is a candidate, not a defect by itself.
- Group repeated symptoms under their root cause. Separate contract violations
  and user-visible risks from preferences; retain good design worth preserving.
- For a reported failure, record the host, action sequence and expected result.
  A helper pass cannot close a production-host defect. A contrary user report
  reopens the affected conclusion without proving a new technical cause.
- For adoption, classify infrastructure, configured system, content workflow
  or provider adapter; inspect only its relevant setup path and manual gates.
  Before a module-complete claim, read the
  [API verification standard](../../knowledge/public-api-verification-standard.md)
  and reconcile the owning ledger through bounded queries.
- Performance findings without measurements are risks or hypotheses, not
  verified bottlenecks. Provider/device/security conclusions require evidence
  appropriate to their boundary, not compilation alone.

Use existing read-only queries/checks in proportion to the decision. If using
the bounded source-review tool, follow its
[evidence boundary](../../knowledge/bounded-source-review.md). Do not run every
validator, create temporary tests or control Unity simply to complete a report.
Required live/external evidence follows the shared
[capability guidance](../unity-architecture/references/capability-routing.md).

## Findings and conclusion

For important findings provide severity (CRITICAL/HIGH/MEDIUM/LOW), confidence
(CONFIRMED/LIKELY/NEEDS VERIFICATION), exact evidence, impact, root cause and
affected owners. Severity is consequence, not confidence. Do not manufacture
findings to fill a quota, or call an unexamined area clean.

Report reviewed coverage, important findings, good design to preserve and
unresolved evidence. Use the user's requested format; otherwise keep the report
proportionate. A repair direction may explain a finding, but selecting a target
architecture belongs to a separately requested design task. A combined
review-and-fix request still needs the existing exact mutation authorization;
the review itself grants no permission.
