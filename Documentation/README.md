# Documentation Standard

The single entry point for this repository's documentation. It decides where
each kind of document lives, who owns it and when it changes. Adopted on
2026-11-28; it replaces the ownership map that used to live in the
[Skills and Documentation Plan](History/SkillsDocumentationPlan.md) and the document
type list in the root [README](../README.md).

Change this standard only by an explicit user decision, and update every
pointer to a moved document in the same change.

**Contents:** [Rules](#rules) · [Where documents live](#where-documents-live) ·
[Start here](#start-here) · [Writing a new document](#writing-a-new-document)

## Rules

- **One fact, one owner.** Each fact is written in exactly one document. Other
  documents link to it instead of copying it.
- **Project knowledge stays in the project.** Personal or cross-project agent
  skills (for example `code-agent-skill`) are generic and are not copied into
  this repository. Repository instructions, documents and `.agents/skills`
  take precedence over them.
- **Hand-written and generated are separate.** Never hand-edit
  `Documentation/UnityArchitect/**`; regenerate it with the
  [documentation exporter](../Tools/UnityArchitect.Documentation/README.md).
- **Dated records are not current instructions.** Plans, reviews, histories
  and knowledge records carry a date and scope; read their status before
  relying on them. When a plan finishes, move it to `Documentation/History/`
  and update every link to it in the same change.
- **Counts drift.** Quote a count only with its date, or query the owning tool
  (architecture manifest, API inventory) instead of copying the number.
- **Standard versus current state.** A standard (what should happen) and a
  description of current source (what happens today) are separate documents
  that link to each other.

## Where documents live

| Kind | Location | Owns | Does not own |
| --- | --- | --- | --- |
| Project entry | [`README.md`](../README.md) | What the repository is, how to run it, first links | Rules, procedures |
| Agent rules | [`AGENTS.md`](../AGENTS.md), nested `AGENTS.md` | Mandatory rules, permissions, workflow selection | Detailed procedures |
| Host entry | [`CLAUDE.md`](../CLAUDE.md) | Loads `AGENTS.md` for Claude Code | Any rule of its own |
| Approved architecture | [`ARCHITECTURE.md`](../ARCHITECTURE.md) | Target layers, ownership, dependency rules | Implementation or test status |
| Orientation | [Architecture Map](ArchitectureMap.md) | One-page map of layers, modules and where to read next | Decisions (links to `ARCHITECTURE.md`) |
| Standards | `Documentation/<Topic>.md`, for example [Application Flow](ApplicationFlow.md) | Approved target behavior and its decisions | Current implementation |
| Current behavior | `Documentation/<Topic>.md`, for example [Startup Flow](StartupFlow.md) | How source and configuration behave today | Targets, plans |
| Active plans | `Documentation/<Topic>Plan.md` | Scope, approved slices, next gate | Reusable rules |
| History | [`Documentation/History/`](History/) | Finished plans and dated reviews, kept as provenance | Current state or instructions |
| Module and tool guides | `README.md` beside the module or tool | Setup, use, contracts, operational limits | Campaign journals |
| Generated reference | [`Documentation/UnityArchitect/`](UnityArchitect/README.md) | Derived module, flow and API pages | Hand-written content |
| Agent knowledge | `.agents/knowledge/` | Verified lessons, checkpoints, evidence ledgers (with metadata) | Procedures that are clearer as normal documents |
| Project skills | `.agents/skills/` | Repository-specific agent workflows and their references | Generic cross-project skills |

## Start here

| Need | Read |
| --- | --- |
| Get oriented | [Architecture Map](ArchitectureMap.md) |
| Ownership and dependency rules | [Architecture](../ARCHITECTURE.md) |
| How the application should start and navigate | [Application Flow](ApplicationFlow.md) |
| How it starts today | [Startup Flow](StartupFlow.md) |
| How modules cooperate at runtime (memory, background, recovery) | [Runtime Flows](RuntimeFlows.md) |
| Use or configure a module | Its README, from the [module index](UnityArchitect/Modules/README.md) |
| Run this project or adopt packages | [New project setup](UnityArchitect/Adoption/NewProjectSetup.md) |
| Export packages or create a starter | [Packaging guide](../Tools/UnityArchitect.Packaging/README.md) |
| Resume the architecture refactor | [Refactor checkpoint](../.agents/knowledge/architecture-refactor-checkpoint.md) |
| Resume Foundation verification | [Campaign checkpoint](../.agents/knowledge/foundation-module-verification-checkpoint.md) |
| Resume startup hardening | [Startup Hardening Plan](StartupHardeningPlan.md) |
| Player progress decisions and evidence | [Player Progress Plan](History/PlayerProgressPlan.md) |
| Dated distribution evidence | [Distribution plan](History/FoundationDistributionPlan.md) |
| Skills/docs decisions and deferred work | [Skills and Documentation Plan](History/SkillsDocumentationPlan.md) |
| Dated findings and repair status | [Project Review](History/ProjectReview.md) |
| Choose an agent workflow | [Skill router](../.agents/skills/unity-architecture/SKILL.md) |
| Locate owners or resume context | [Project context](../.agents/skills/unity-project-context/SKILL.md) |
| Review or design | [Review](../.agents/skills/unity-review/SKILL.md) / [Design](../.agents/skills/unity-design/SKILL.md) |
| Build or modify behavior | [Create](../.agents/skills/unity-create/SKILL.md) / [Change](../.agents/skills/unity-change/SKILL.md) |
| Check an outcome | [Verify](../.agents/skills/unity-verify/SKILL.md) |
| Reconcile docs or lessons | [Knowledge maintenance](../.agents/skills/project-knowledge-maintenance/SKILL.md) |
| Agent usage examples (optional) | [Working with an Agent](AgentGettingStarted.md) |

Plans have separate scopes: a completed gate in one does not close another,
and an old pending entry does not select today's task.

## Writing a new document

1. Check the table above. If an owner already exists, update it instead of
   creating a new document.
2. Place a new hand-written document in `Documentation/` using a PascalCase
   topic name (`<Topic>.md`, `<Topic>Plan.md`), or beside the code it
   describes when it is a module or tool guide.
3. Open it with a title and one paragraph stating: what it is (standard,
   current behavior, plan or record), the date and source it was checked
   against, and links to the related standard or current-state document.
4. Add an "Update this document when …" line naming what makes it stale.
5. Add it to [Start here](#start-here) when readers need to find it, then run
   the documentation exporter `--check`, because hand-written documents are
   exporter inputs.
