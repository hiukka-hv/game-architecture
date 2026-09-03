# Project Knowledge Capability

Read this reference when capturing, retrieving, auditing, or resuming durable
project knowledge. `unity-architecture` is the single owner. `AGENTS.md` defines
repository policy, `.agents/knowledge` stores records, and the
`knowledge-curator` responsibility applies the workflow; none is a separate
controller.

## Capture Contract

Search the metadata index and relevant canonical records before creating a new
record. Update an existing owner when its scope already covers the learning.
Create durable knowledge only for a verified project fact, validated reusable
pattern, approved decision, recurring investigation, maintained standard,
checkpoint, or plan that will change future work.

New or materially updated Markdown records use scalar YAML frontmatter so the
repository tool can index them without loading the body:

```yaml
---
knowledgeType: investigation
topics: unity automation, domain reload, test runner
scope: project automation
claimState: mixed
confidence: medium
verifiedAt: 2026-09-03
evidence: request ids, source hashes, and exact NUnit results in this record
freshness: source-bound
invalidatedBy: changed source hash, Unity version, package graph, or Editor state
---
```

Required fields are `knowledgeType`, `topics`, `scope`, `claimState`,
`confidence`, `verifiedAt`, `evidence`, `freshness`, and `invalidatedBy`.

- `knowledgeType`: `project-fact`, `reusable-pattern`, `decision`,
  `investigation`, `standard`, `plan`, `checkpoint`, or `archived`.
- `claimState`: `verified`, `approved`, `hypothesis`, `mixed`, `superseded`, or
  `archived`.
- `confidence`: `high`, `medium`, or `low`; it describes evidence strength, not
  importance.
- `freshness`: `source-bound`, `version-bound`, `date-bound`, `device-bound`,
  `policy-bound`, or `manual`.
- `evidence` identifies the proof and where its exact details live. Do not copy
  generated snapshots or transient logs into the record.
- `invalidatedBy` names concrete changes that require reconciliation.

Keep verified facts, approved decisions, technical inferences, and hypotheses
separate in the body. A record with `claimState: hypothesis` or `mixed` must
contain a `## Hypotheses` section. Each hypothesis states the missing validation
needed for promotion. Never use confidence to promote an inference into a fact.

## Retrieval

Build the governance metadata index first. For a task-relevant shortlist, run:

```powershell
python .agents/skills/unity-architecture/scripts/validate_governance.py `
  knowledge "request terms" --max-results 6 --compact
```

The query returns metadata and match reasons only. Open the body of the smallest
relevant set, normally one to three records. Increase the result limit only when
the returned unmatched terms or explicit references justify expansion.

Use this authority order:

```text
current repository, configuration, or generated evidence
-> fresh verified project record
-> approved decision within its declared scope
-> dated external fact
-> technical inference
-> hypothesis
```

Archived and superseded records are excluded unless the task explicitly asks
for history. A legacy record without the capture metadata may still guide
navigation, but it cannot establish freshness or override current evidence.
Likewise, a `date-bound` external record is navigation only when a request asks
for the current or latest state until the external fact is refreshed.

## Reconciliation and Invalidation

Before using stored knowledge to plan mutation or declare a current fact:

1. Check the record scope and claim state.
2. Compare its freshness basis and invalidation conditions with the current
   source, manifest, package version, external date, Editor session, or device.
3. Keep conflicting evidence visible and prefer the more authoritative current
   source.
4. Mark an invalidated record stale, superseded, or archived instead of silently
   rewriting history.
5. Update evidence, confidence, verification date, and invalidation conditions
   only after the new validation succeeds.

Metadata validation proves record shape, not the truth of its claims. Source
hashes, compilation, tests, live observation, official documentation, and
device evidence remain owned by their normal validation boundaries.
