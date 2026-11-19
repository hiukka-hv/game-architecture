# Unity Architect

A reusable Unity architecture with a Game-owned sample application. Reusable
modules live under `Assets/UnityArchitect`; the reference game's composition and
content live under `Assets/Game`. Keep this checkout as the Foundation source;
build production games in separate consumer projects using exported packages.

## Start here

Choose the task you need:

- **Use Foundation in a real game:** follow the
  [Packaging guide](Tools/UnityArchitect.Packaging/README.md) to preview a starter
  or package update, then apply only the reviewed selection. Keep product content,
  credentials and provider setup in the consumer; do not copy this entire checkout.
- **Develop Foundation:** change reusable implementation here, preserve its tests
  and reference game, then export a new package version. Do not maintain hidden
  framework patches inside a consumer.
- **Run the reference game:** use the steps below. This sample remains an example
  and integration host, not the starting content required by every game.

Agent usage examples are optional: [Working with an Agent](Documentation/AgentGettingStarted.md).
They are not a prerequisite or an active onboarding campaign.

1. Install the Unity version in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)
   and open this repository through Unity Hub. Wait for package resolution and compilation.
2. Open [Bootstrap.unity](Assets/Game/Scenes/Application/Bootstrap.unity), review
   the Game runtime/service configuration, and enter Play Mode. Startup runs
   through GameFlow to the configured initial route.
3. Follow the [Game guide](Assets/Game/README.md) for scene composition and
   configuration. External login/cloud/store providers require their own setup;
   signing in to Unity Hub does not configure those providers.

## Documentation

- [Architecture and ownership](ARCHITECTURE.md)
- [Startup flow](Documentation/StartupFlow.md): how the game composes and starts (installer order, GameFlow phases, routing)
- [Documentation index](Documentation/UnityArchitect/README.md) and [module index](Documentation/UnityArchitect/Modules/README.md)
- [Running this project and adopting packages](Documentation/UnityArchitect/Adoption/NewProjectSetup.md)
- [Authentication](Assets/UnityArchitect/Modules/Authentication/README.md), [Player Progress](Assets/UnityArchitect/Modules/PlayerProgress/README.md), and [Optimization](Assets/UnityArchitect/Modules/Optimization/README.md)
- [Dated project review and its repair status](Documentation/ProjectReview.md)

### Document types

- **Hand-written:** `README.md`, `ARCHITECTURE.md`, `AGENTS.md`, `Documentation/StartupFlow.md`, module READMEs. Edit these directly.
- **Generated snapshots:** `Documentation/UnityArchitect/**` (headers carry `status: "generated"` and a fingerprint). Do not hand-edit. Regenerate through the [documentation exporter](Tools/UnityArchitect.Documentation/README.md).
- **Evidence and history:** `Documentation/ProjectReview.md`, `Documentation/PlayerProgressPlan.md`, `.agents/knowledge/**`. These are dated records, not current instructions. Read the dated status before relying on them.

Snapshots carry different dates, so counts such as assemblies or modules differ between documents. Quote a count only with its date.

## Choose the right guide

| Need | Authoritative starting point |
| --- | --- |
| Understand ownership and dependency rules | [Architecture](ARCHITECTURE.md) |
| Use or configure a module | Its README, linked from the module index above |
| Resume Foundation verification | [Campaign checkpoint](.agents/knowledge/foundation-module-verification-checkpoint.md) |
| Resume player progress work | [PlayerProgress reading guide](Documentation/PlayerProgressPlan.md) |
| Resume startup hardening work | [Startup hardening plan](Documentation/StartupHardeningPlan.md) |
| Export packages or create a starter | [Packaging guide](Tools/UnityArchitect.Packaging/README.md) |
| Check dated distribution evidence | [Distribution plan](Documentation/FoundationDistributionPlan.md) |
| Check skills/docs decisions and deferred work | [Skills/docs plan](Documentation/SkillsDocumentationPlan.md) |
| Choose a task workflow | [Skill router](.agents/skills/unity-architecture/SKILL.md) |
| Locate owners or resume context | [Project context](.agents/skills/unity-project-context/SKILL.md) |
| Evaluate correctness or choose a design | [Review](.agents/skills/unity-review/SKILL.md) / [Design](.agents/skills/unity-design/SKILL.md) |
| Build or modify behavior | [Create](.agents/skills/unity-create/SKILL.md) / [Change](.agents/skills/unity-change/SKILL.md) |
| Check an outcome | [Verify](.agents/skills/unity-verify/SKILL.md) |
| Reconcile docs or reusable lessons | [Knowledge maintenance](.agents/skills/project-knowledge-maintenance/SKILL.md) |

These plans have separate scopes. A completed distribution gate does not close
module/device verification, and an old pending entry does not select today's
task. Use each plan's reading guide and dated evidence; archived histories are
provenance, not active instructions. The linked skill sources are implemented
in this repository; availability in another client or copied project must still
be checked. They are selectable workflows, not a mandatory sequence of agents.

## Validation and contributions

Keep reference content, regression tests, validators and evidence in this source
repository. Generated caches and local build outputs are ignored, not deliverables;
deleting them is not required for a clean package. Use the exporter allowlists.

Use Python 3.12+ for `python -B Tools/UnityArchitect.Validation/check_source.py`.
This runs source checks; Unity compilation, workflow tests and device measurements
are separate evidence. See the [documentation exporter](Tools/UnityArchitect.Documentation/README.md)
for regeneration and drift checks. Generated documentation is a dated evidence
snapshot, not a claim that every module or provider workflow is complete.

Read [AGENTS.md](AGENTS.md) before repository changes. Preserve persisted IDs,
keep configurable choices with their owning module, and use config-backed
selectors for existing references rather than requiring manual ID entry.
