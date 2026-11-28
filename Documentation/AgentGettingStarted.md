# Working with an Agent

Optional usage reference, retained after the user clarified that the goal is
support for development tasks, not a new-user onboarding campaign. Consumer
skill distribution and alternative-client work are not active next steps.
Use the [README](../README.md) for Foundation source and game-consumer workflows.

Start with the result you want, not a skill name. The agent should find the
relevant owners, explain material choices and use the smallest suitable workflow.
You do not need to understand the framework before asking a question.

## Your first request

> I am new to this project. Identify whether this is the framework source or a
> game using it. Explain the startup flow and what you can inspect or verify in
> this environment. Do not modify files or open Unity yet.

Expect a short project map, relevant entry points, capability limits and one
useful next step. This is not a request for a full audit, package installation,
cloud login or automatic repair.

## Identify the project before changing it

| Evidence | Working interpretation |
| --- | --- |
| `Assets/UnityArchitect` source and packaging tools | Source candidate; confirm its README and AGENTS |
| `FoundationRelease.json` and `com.unityarchitect.*` packages | Consumer candidate; inspect manifest and instructions |
| Missing or mixed markers | Report uncertainty and inspect the relevant composition; do not guess from a folder name |

In this source checkout, `Assets/Game` owns the sample game's composition and
content. In a consumer, Game owns the product and resolved framework packages
remain read-only under its instructions. Report a package defect for repair in
the source project rather than inserting an untracked consumer patch.

The current starter does not distribute this checkout's complete skill library.
Do not assume `.agents` tools, knowledge records or source-project paths exist
in a new game. Use that project's actual instructions and package documentation.
Copying all source-project history is not an onboarding solution.

## What the agent should check

Only check capabilities relevant to your request. For an initial orientation,
use local instructions, manifests, script paths and available tool metadata;
report untested capabilities as unknown rather than launching tools to prove them.

- **Read and edit:** can the environment access this checkout, and what changes
  are already present? Tool access does not authorize an edit.
- **Skills:** are the relevant files present and discoverable by the active
  client? A file on disk alone does not prove automatic selection.
- **Source checks:** are the documented scripts and required interpreter available?
  For this checkout, source validation requires Python 3.12 or newer. Verify
  executable versions only when needed; do not automatically install dependencies.
- **Unity checks:** distinguish an automation script being present from an
  authorized, connected Editor and a current compile/test result. Do not start,
  refresh, restart or query live Unity just for orientation.
- **UI, device and providers:** identify the needed host, tool and permission.
  Screenshots, compilation and mock responses cannot establish every live result.
  Never inspect credentials merely to report capability availability.

Summarize what is usable now, what remains unverified or unavailable, and the
smallest next action. Missing Unity access need not block a source explanation.
Recheck only changed or newly relevant capabilities, not the whole setup per task.

## Ask for work in ordinary language

| Example request | Expected handling |
| --- | --- |
| Explain how startup reaches the first scene | Trace actual owners; no unsolicited edits |
| Review saving for data-loss risks, without fixing anything | Findings, evidence and uncertainty; no mutation |
| Add a saved inventory with QA inspection | Reuse state/save owners; propose a complete, bounded feature |
| Add another login provider | Inspect its contract; separate code from external setup |
| I cannot drag to select text in this field | Verify the actual interaction, not cosmetic focus |
| Improve loading stutter | Form a hypothesis and identify measurements; do not claim performance from compilation |
| Continue the approved task | Resume its incomplete gate using current evidence and unchanged approval |

Include a failing action, desired outcome and constraints when you know them.
For example: "Keep the save format compatible; do not enter Play Mode; I will
check the mobile UI." The agent should ask only for choices that materially
affect the result, not require you to choose its internal workflow.

## Approval and completion

Follow the active project's AGENTS rules. In this source checkout, mutations
need an exact file/action list and its approval fingerprint. A phase proposal
should include its expected code, tests and documentation together. New scope
needs approval; unchanged continuation does not. Local edits do not authorize
Unity, account changes, publishing or installation.

A useful handoff separates implemented changes, automated checks, actual
workflow verification and unresolved work. If the interaction still fails,
report the steps: that reopens the outcome even if a helper test passed.

For another agent client, verify instruction discovery, tools and approval
handling first. Current source-project orchestration still names Codex; the
configurable provider runner is not a verified replacement for that controller.

## Where to go next

- [README](../README.md): project entry points and task-specific skill links.
- [Architecture](../ARCHITECTURE.md): approved ownership, not completion status.
- [Skills/docs plan](History/SkillsDocumentationPlan.md): completed work and deferred proposals.
- [Packaging guide](../Tools/UnityArchitect.Packaging/README.md): consumer creation
  and updates; read it before packaging work, not for every feature request.
