# Capability Routing

Read this reference when a task may need Unity MCP, official web research,
ChatGPT or another advisor, a connected external service, or manual device work.
Codex remains the decision owner before and after every capability call.

## Selection Rule

Choose the fastest capability that has enough authority and freshness for the
specific question. Start narrow and escalate only when the current source
cannot establish the required fact.

```text
Verified project knowledge
-> focused source, assets, configuration, or generated manifest
-> live Unity observation
-> official external documentation
-> approved advisory model or connected external service
-> human or target-device validation
```

This is an authority ladder, not a mandatory sequence. For example, a live
console question may go directly to Unity MCP after confirming the target
Editor instance; a current SDK version may go directly to official docs.

## Capability Matrix

| Need | Primary capability | Use when | Do not use when |
| --- | --- | --- | --- |
| Project policy or learned fact | AGENTS, skills, `.agents/knowledge` | A current canonical record exists | Evidence is stale or does not answer the question |
| Ownership, assembly, exact path | Manifest query plus focused source | Static project evidence is sufficient | The claim depends on current Editor/runtime state |
| Live scene, console, import, tests | Authorized Unity MCP observer | Static evidence cannot establish current state and the user authorized observation | Source or generated evidence already proves the decision |
| Unity API shape | Unity reflection, then official Unity docs | Version-specific API certainty matters | Project code already wraps the API and the wrapper is the decision boundary |
| Current SDK/package/platform fact | Official web or repository | The fact may have changed | Fresh verified knowledge already covers the exact version |
| External account/service data | Existing connected plugin or API | User placed that account/data in scope | Local configuration alone answers the question |
| Ambiguous or high-value plan | Approved ChatGPT/external advisory | A bounded independent opinion materially reduces decision risk | The plan is straightforward or only project facts are missing |
| Mechanical formatting | Formatter/linter | A configured deterministic tool exists | Architecture or semantics are being decided |
| Compilation | Local compiler or Unity-generated projects | Source changed and the affected assemblies are known | No code or assembly surface changed |
| Runtime/device quality | Play Mode or human device validation | Timing, rendering, input, lifecycle, or platform behavior matters | Compilation or static checks fully establish the claim |

## Unity MCP

Unity MCP is not a default capability. Set `requires.liveUnity` only when static
evidence is insufficient and the user has explicitly authorized
`unityObservation`. That authorization permits observation only; scene, asset,
Play Mode, package, menu, and project-setting changes additionally require an
exact `unityMutation` list and approval.

1. Identify the intended Unity instance and confirm Editor state before asking
   for live evidence.
2. Prefer resources and summary queries before broad tool calls. Paginate large
   results.
3. For API questions, prefer reflection, then project assets/source, then
   official documentation.
4. Read the console after script/import operations and run only focused tests.
5. Keep live results in the Evidence Pack with instance and freshness context.

A read connection or `unityObservation` approval does not authorize visible UI
control. A production-window interaction test needs separately approved exact
Unity actions and an available supported UI capability, or a user-performed
manual checkpoint. The non-UI bridge cannot replace that evidence. If neither
is available, leave the workflow unverified rather than testing a different host
and calling the production defect fixed.

When `Tools/UnityArchitect.Automation/unity_automation.py` is installed, use
its filesystem request/result protocol before MCP for non-UI source import,
compiler diagnostics, assembly discovery, and focused Edit Mode tests. Require
a matching token and canonical source hash, every requested assembly, and a
nonzero test count. Keep one request active at a time and do not run it
concurrently with a manual Test Runner session. This evidence does not replace
live Console, scene, Play Mode, device, visual, or performance observation.

If MCP is unavailable, continue with bounded static evidence when it is enough;
otherwise report the exact live fact that remains unverified and the required
manual or future MCP validation.

## Official Web Research

Search only for a missing, stale, conflicting, time-sensitive, or
version-specific external fact. Prefer primary sources: official Unity,
provider, package, standards, or repository documentation. Record source URL,
version/date, and which claim it supports.

Stop when the decision has sufficient authority. Do not collect several sources
that all repeat the same claim, and do not turn a general web pattern into a
project rule without project evidence.

## External Planning Advisor

ChatGPT or another model is a bounded advisor, not an orchestrator. Codex sends
only an approved Planning Packet:

```text
Decision to review
Verified facts and their boundaries
Constraints and excluded areas
Candidate options
Risks and validation criteria
Requested output shape
```

Do not send secrets, credentials, personal paths, broad source trees, or
unapproved account data. The advisor may compare options, challenge assumptions,
or identify missing questions. It may not:

- dispatch specialists or tools;
- change the Work Order or permission state;
- declare a project fact without project evidence;
- create or apply the exact mutation list;
- decide the final plan.

Codex reconciles the response against authoritative evidence and records what
was accepted, rejected, or still hypothetical.

## Plugins and External Services

Prefer a capability that is already installed and connected. Inspect its scope
and permission surface before use. Suggest or install a new plugin only when an
external account or service materially improves the current task and no
existing capability can provide the required data.

Connection, installation, external reads, and external writes are distinct
permissions. Never infer write permission from a connected read capability.
Never install, connect, publish, message, upload, or change external state
without the relevant user authorization.

## Parallelism

Parallelize only independent evidence questions with non-overlapping ownership.
Codex provides each worker or capability a bounded input and remains the only
dispatcher. Do not parallelize stages whose output defines the next stage, such
as exact scope before approval or implementation before validation.

Prefer inline reasoning when coordination would cost more than the expected
work. A specialist label does not require a separate agent or task.

## Retry and Stop Conditions

- Retry a transient read once when the same call is safe and likely to succeed.
- Change capability or report a boundary after repeated equivalent failure;
  do not loop across providers.
- Retry only to obtain a named missing fact. An unchanged input and unchanged
  failure without a new hypothesis is not a reason for another expensive call.
- Stop before any new permission class, expanded path set, external data
  disclosure, Unity mutation, or external write.
- Stop research when enough evidence exists to decide and validate.
- Preserve partial verified evidence in the Resume Packet when a capability is
  unavailable.
