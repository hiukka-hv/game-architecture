# Project Knowledge Capability

Read this reference when capturing, retrieving, auditing, or resuming durable
project knowledge. [Knowledge maintenance](../../project-knowledge-maintenance/SKILL.md)
owns the workflow; this reference remains its canonical detailed procedure.
`AGENTS.md` defines repository policy, `.agents/knowledge` stores records, and the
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
4. Mark the affected claim unresolved or superseded in the existing record,
   retaining dated evidence that remains valid. Use a supported `claimState`
   such as `mixed` or `superseded` when the whole record changes authority; do
   not invent a `stale` enum. Keep approved policy separate from implementation
   success, and include contradictory user observations in invalidation checks.
5. Update evidence, confidence, verification date, and invalidation conditions
   only after the new validation succeeds.

Metadata validation proves record shape, not the truth of its claims. Source
hashes, compilation, tests, live observation, official documentation, and
device evidence remain owned by their normal validation boundaries.

## Continuous Improvement Loop

Learning here means maintained project knowledge and better task procedures,
not model-weight training or a guarantee of improvement after every task.
Use this loop after a non-obvious failure, reusable success, repeated waste, or
explicit user correction; routine unchanged work needs no new record.

1. **Observe:** compare the requested outcome with the actual result. Separate
   a reported symptom, a reproduced fact, a proposed cause, and a validated fix.
   A user report can invalidate completion without proving the technical cause.
2. **Extract:** identify the smallest decision that should change next time,
   its applicable host/version/owner, exclusions, and evidence. Generalize only
   the demonstrated boundary, not an unexplained workaround.
3. **Check:** search the existing owner. Reconcile duplicate or conflicting
   lessons before adding text. Test a proposed procedure on the failure case
   and a different relevant case to catch overfitting; retain uncertainty when
   that second case or the real host cannot be tested.
4. **Retain:** update the canonical record within approved scope. Use project
   knowledge for facts and bounded findings, a skill reference for a proven
   repeated procedure, and a tested script only for deterministic repeated work.
   Do not add a new skill or universal AGENTS rule for every incident.
5. **Reuse:** retrieve the lesson by the next task's actual ownership and
   symptoms, check freshness, and state the decision it changes when material.
   Stored knowledge that is never selected has not improved that workflow.
6. **Compare:** assess whether reuse avoided the known error or unnecessary
   work without introducing a regression. Improve, narrow, merge, or retire
   the lesson when contrary evidence appears. Preserve useful context and
   update links when retiring a record under approved scope.

For a retained lesson, the body should make the following discoverable without
an additional schema: trigger/context, observation, changed decision, evidence,
non-applicable cases, invalidation condition, and reuse outcome when available.
Do not fabricate a reuse success before a later matching task provides it.

## Measuring Usefulness

Use [agent-workflow-evaluation.md](agent-workflow-evaluation.md) when modifying
agent behavior. Compare equivalent task cases for correctness, unnecessary
calls, repeated reads/approvals, and instruction volume. A byte/character count
is only a context-footprint proxy, not measured token use or latency. Record
only available measurements and distinguish deterministic router tests from
actual agent decisions. Smaller instructions are useful only if safety and
acceptance behavior do not regress.

More records, higher confidence labels, and more passing tests are not proof
of a better agent. Summarize a material learning result in the owning record or
handoff; do not create a perpetual journal, self-improvement automation, or
unapproved external evaluation service. Learning never expands permissions.
