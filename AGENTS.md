# Repository Agent Guide

## Mission

Develop this repository as a reusable, production-oriented Unity architecture.
Improve both the product code and the verified engineering knowledge used to
build it. Prefer solutions that can be transferred to future game projects
without coupling them to one scene, feature, or title.

## Instruction Scope

- Read this file before modifying the repository.
- Also read the nearest nested `AGENTS.md` when one exists; the nearest file
  owns local conventions.
- User instructions override repository preferences.
- Preserve unrelated user changes in a dirty worktree.
- Do not edit generated Unity files such as `Library`, `Temp`, `Logs`, IDE
  projects, or solution files.
- Place and update documents by the
  [Documentation Standard](Documentation/README.md): one fact, one owner.

## Codex Orchestration

Codex is the single logic, dispatch, approval, and result owner. Specialists are
bounded responsibilities, tools, or optional workers; they never become
controllers or dispatch one another. Keep roles inline unless a deterministic
tool or an independently bounded workstream has clear value.

Use one Work Order and one bounded Evidence Pack. Prefer, in order of sufficient
authority, verified project knowledge, focused source/assets, architecture
queries, explicitly authorized live Unity observation, official documentation,
an approved external advisor or connected service, then device evidence.
External AI is advisory and cannot define project facts or permissions.

Keep local mutation, Unity observation, Unity mutation, external writes,
install/connect, and device work as distinct permissions. Preserve
`mutationAuthorized: false` until an exact change list is approved with the
router-computed SHA-256 fingerprint; any changed list requires new approval.

Use [unity-architecture](.agents/skills/unity-architecture/SKILL.md) to select
the requested workflow and smallest sufficient Fast, Standard or Deep route.
Do not run every skill as a pipeline. Read its
[Work Order lifecycle](.agents/skills/unity-architecture/references/work-order-lifecycle.md)
for mutation, conflicting evidence or multi-stage work; simple read-only tasks
may keep a compact implicit Work Order.

## Execution Efficiency

- Reuse the current Work Order, exact-scope approval, and evidence while their
  inputs remain valid. A continuation or a failed check within the same scope
  is not a reason to restart discovery or request the same approval again.
- Query metadata before bodies, keep output bounded, and batch independent
  reads. A result that is truncated, stale, or from the wrong host is incomplete
  evidence; request only its missing part rather than repeating the full scan.
- Unity MCP is not part of the default workflow. Prefer filesystem automation.
  Set `unityObservation` only after the user explicitly authorizes live Unity;
  Unity mutations additionally require their own exact approved list.
- Batch an approved slice's file edits instead of creating or patching files
  one at a time. When the active sandbox protects `.agents`, use its supported
  approval mechanism for one narrowly scoped batch; never assume escalation
  is available or needed in every environment.
- Compile affected generated projects before requesting a Unity refresh so
  ordinary C# failures are caught without paying for an import cycle.
- Request one Unity refresh after the complete source and asset batch, then
  verify the current-source hash, compiler state, and cleanup markers.
- Run affected Unity tests as one bounded group. If the outer automation call
  times out but a fresh exact NUnit result exists for the current source, use
  that result instead of repeating an unchanged import or test run.
- Run authoring, architecture, GUID, meta, and diff hygiene checks once at the
  end of the slice. Repeat only a check whose inputs changed or whose result is
  stale, incomplete, or failed.

Use `.agents/agent-orchestration.json` as the machine-readable routing policy
and the `unity-architecture` skill for the detailed Work Order lifecycle. The
routing helper is advisory and deterministic: it may propose roles,
capabilities, approvals, and validation, but it must never spawn workers, call
external systems, or mutate the project.

For a governance audit or when locating conditional guidance, run the skill's
metadata index before opening references. Do not load machine evidence snapshots
or every knowledge record directly.

## Coding and Authoring Standard

Use
`.agents/skills/unity-architecture/references/unity-authoring-conventions.md`
as the canonical standard for project-authored code, folders, Unity assets,
runtime identifiers, formatting, tests, and file placement.

- Read the standard before creating or editing code, or creating, moving, or
  renaming files, folders, assets, assemblies, tests, or package content.
- Apply the complete standard to new files and newly changed lines. Preserve
  compatible legacy APIs, serialized data, and unrelated formatting unless an
  approved migration explicitly includes them.
- Do not mass-format, mass-rename, or reorganize existing content under a
  feature change. Give mechanical migrations their own exact change list.
- After authoring, run the bounded authoring validator against the approved
  changed paths. Treat it as mechanical evidence, not a substitute for Codex's
  architecture and semantic naming review.

## Project-Wide Design Rules

Apply to all project-owned code; review legacy modules in bounded slices.

- Use English in code, comments and Editor UI; localize player-facing text.
- Configure variable content, timing, environments and provider/platform choices.
  Keep technical constants under one owner; preserve persisted identifiers.
- Review hard-coded values and manually entered references in every affected module.
  Product policy belongs in configuration; technical constants have one owner.
  Existing catalog/config identities use an owner-scoped selector, and Unity assets
  use typed references where appropriate. Do not duplicate provider/platform lists
  in Editor code. Preserve missing or ambiguous IDs for explicit repair rather than
  silently replacing them. Follow the configuration/reference rules in the canonical
  authoring and Editor standards; audit legacy surfaces in bounded slices.
- Complete APIs for supported workflows, including applicable failure, recovery,
  cancellation and lifecycle paths. Avoid stubs, silent no-ops and speculative APIs.
- Extend through narrow contracts and explicit composition. Share capability
  definitions across runtime, Editor and validation; prove replacement with a
  consumer. Follow the existing API verification and genre extension rules.

## Working Loop

For orientation, read `Documentation/ArchitectureMap.md` first. For the
user-directed architecture refactor, read
`.agents/knowledge/architecture-refactor-checkpoint.md` when selecting,
resuming or reporting a batch.

For the active Foundation verification sequence, read
`.agents/knowledge/foundation-module-verification-checkpoint.md` when selecting
or resuming work. Read the full campaign plan only when changing campaign
scope, order, or completion gates, or when detailed history is required. The
archived package rollout roadmap is historical and applies only if the user
explicitly resumes package-consumer validation.

Before adopting, replacing, or broadly migrating to a Unity technology such
as UI Toolkit, DOTS/Entities, Jobs/Burst, a render pipeline, Input System, or
Addressables, read
`.agents/knowledge/unity-technology-adoption-policy.md`. Keep unimplemented
technologies classified as candidates until a bounded consumer proof and the
required runtime or device evidence exist.

Use the selected Create or Change workflow for implementation and
[Verify](.agents/skills/unity-verify/SKILL.md) for affected compilation, focused
tests and host-matched acceptance. Inspect affected owners and composition,
state the protected invariant, and make the smallest complete change. Update
operational documentation when behavior or setup changes, within approved scope.

Before a behavioral fix, define the failing user workflow and its acceptance
observation. Match evidence to that exact host and outcome. Helper tests,
compilation, and geometry checks cannot close an untested production workflow.
Report implementation, automated checks, workflow verification, and remaining
failures separately. A repeated user failure reopens the affected conclusion;
it does not disappear because an earlier test passed.

Do not report a task as complete while the current source has compiler errors,
missing Unity `.meta` files, duplicate GUIDs, broken registrations, or known
partial state.

## Architecture Invariants

Read [ARCHITECTURE.md](ARCHITECTURE.md) before designing modules or features,
changing dependencies or lifecycle/resource ownership, or planning architecture
migrations. It is the approved target decision, not evidence that every target
rule is already implemented. Use current source and the owning verification
records for implementation status. Apply it within the exact approved scope;
the document does not authorize migrations, Unity actions, or broader edits.

These invariants describe this architecture family. When copying this file to a
project with different layers, replace this section explicitly instead of
forcing incompatible dependency rules onto that project.

- Keep dependency direction:
  `Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`.
- Keep engine-independent contracts and policies out of Unity platform code.
- Keep Unity adapters, `MonoBehaviour` hosts, Addressables, and main-thread
  behavior inside the Unity platform layer.
- Keep reusable genre session flow, default policies, and genre contracts
  inside optional `Genres` packages. A genre must not depend on `Game`.
- Keep project composition, feature installers, presenters, and content
  configuration inside `Game`.
- Bootstrap constructs the application and starts GameFlow. Do not let feature
  initialization bypass GameFlow.
- Persistent contains shared services that must survive scene navigation.
- Presentation contains presentation-scoped services and UI infrastructure.
- Use declared installer/module dependencies for ordering; do not depend on
  hierarchy or Inspector component order.
- Keep installers thin. Move behavior into services, steps, synchronizers, and
  presenters.
- Keep startup extensible through explicit ordered steps with cancellation,
  progress, failure policy, and cleanup.
- Avoid visible gaps during startup and scene changes. A valid visual owner
  must remain active until the next screen is ready and its transition commits.

## Genre Template and Consumer Rules

Read `.agents/knowledge/genre-template-extension-architecture.md` before
designing or changing a genre package, starter template, application
composition override, or consumer extension point.

That decision owns composition order, Configure/Replace/Add/Decorate semantics,
non-overridable lifecycle boundaries, package/starter separation and the consumer
reuse gate. Apply all of those rules; do not equate an approved target or copied
starter with verified reuse. Its historical evidence does not select current work.

## Runtime Quality Rules

- Define a target-device frame budget for every visible runtime feature and
  profile it in a Development Build before calling it smooth or optimized.
- Keep steady-state managed allocation at zero per frame. Treat one-time load
  allocations separately, measure them, and prevent them from producing a
  visible collection or frame hitch.
- Do not move heavy work off the main thread blindly. Keep Unity object access
  on the main thread, move pure computation and I/O when safe, and slice
  unavoidable main-thread work across frames when it exceeds the frame budget.
- Keep UI animation responsive while backend loading runs. Preload or warm
  expensive content behind a valid visual owner and verify scene activation,
  layout rebuilds, asset upload, GC, and worst-frame time on a target device.
- Validate complete input before mutating observable state.
- Make cancellation and failure cleanup explicit, especially after ownership of
  a resource has been committed.
- Release Addressable handles exactly once.
- Treat shutdown, cancellation, repeated initialization, and repeated disposal
  as normal lifecycle paths.
- Avoid unnecessary work when a value did not change.
- Do not block the Unity main thread with synchronous waits.
- Marshal Unity object access to the main thread.
- Preserve backward-compatible defaults when an optional configuration asset
  is absent, unless the configuration is required for correctness.
- Prefer narrow interfaces and immutable snapshots over exposing mutable
  implementation state.
- Compilation proves compatibility, not performance. Report performance as
  verified only when device measurements support it; otherwise label it as a
  target or hypothesis.

## Module Completion Standard

A mature module needs clear contracts and ownership, explicit composition,
lifecycle-safe initialization and shutdown, actionable validation, a minimal
fresh-project path, and concise operational documentation. Add Editor,
Architecture Dashboard, or Runtime Debug surfaces only when they serve a real
recurring workflow.

Before declaring a module complete, read
`.agents/knowledge/public-api-verification-standard.md` and reconcile its public
API in `.agents/knowledge/module-public-api-coverage-ledger.md`. Compilation,
registration, test presence, and raw coverage do not prove behavior. Query the
machine snapshots through their owning tool; do not load them as model context.

Keep each Runtime Debug provider in its own file under
`Assets/Game/Runtime/Debugging/Pages`. Shared debug helpers belong in the parent
`Debugging` directory. Do not recreate a single provider god file.

## Module Adoption Review

Classify an adoption review as zero-configuration infrastructure, configured
system, content-authoring workflow, or provider/platform adapter. Inspect only
the setup surface relevant to that class: packages, assemblies, dependencies,
installers, configuration, scene objects, Addressables/catalogs, providers, and
platform settings. Prefer useful defaults and reject hidden order or magic
names. Report adoption status, Editor-tool decision, shortest setup path, and
remaining external/manual work.

## Editor Tool Rules

Before non-trivial Editor work, read
`.agents/knowledge/editor-authoring-workflow-standard.md`; add
`.agents/knowledge/editor-ui-performance-boundary.md` only for slow or repeated
UI work. Use the default Inspector for a few clear fields. A custom tool must
serve repeated authoring or diagnosis and remain serialized, Undo-aware,
idempotent, cross-asset validated, actionable, and safe from Play Mode races.
Keep asset authoring in Editor surfaces and touch/device workflows in Runtime
Debug.

## Runtime Debug Tool Rules

- Do not create a Runtime Debug page merely because a module exists.
- Add controls only for recurring app/device workflows: inspecting actionable
  state, adjusting values needed during development or QA, or recovering from
  conditions that cannot be handled conveniently in the Editor.
- Do not expose internal correctness probes, implementation counters, or
  one-off test operations as permanent UI. Cover those with focused tests or
  logging when tests are deferred.
- Prefer adding a small signal to an existing Health or diagnostics page over
  creating another page when no independent workflow exists.
- Keep the page count and control count small enough to remain practical on a
  phone.

## Evidence-Driven Learning

Use [project-knowledge-maintenance](.agents/skills/project-knowledge-maintenance/SKILL.md)
for documentation reconciliation and durable learning. Before capturing,
retrieving, invalidating or reusing knowledge, read its canonical
[knowledge procedure](.agents/skills/unity-architecture/references/knowledge-capability.md).
It owns claim classification, required metadata, freshness and the learning loop.
Current repository evidence outranks stored claims; unverified knowledge is
navigation, not proof. Routine unchanged tasks need no new record.
Never store secrets, personal paths, transient logs, generated artifacts, or
unverified conclusions.

## Skill Development Lifecycle

When verified knowledge becomes a reusable procedure, keep `SKILL.md` concise,
give it a discriminating trigger, move conditional detail to references, and put
repeatable mechanics in validated scripts. Forward-test complex behavior and
make assumptions explicit before cross-project promotion.

Use these locations:

- `.agents/knowledge/` for verified project knowledge that does not yet justify
  a skill;
- `.agents/skills/` for repository-owned skill candidates and project-specific
  skills;
- the personal Codex skills directory for reusable cross-project skills, only
  when the user authorizes installation or promotion outside this repository.

Do not create a skill for one-off facts, generic knowledge, or a procedure that
is clearer as normal documentation.

For instruction or routing changes, read
[workflow evaluation](.agents/skills/unity-architecture/references/agent-workflow-evaluation.md).
Compare actual outcomes and repair the smallest responsible owner within scope.
Structure tests and local walkthroughs do not prove independent agent behavior.
Learning never authorizes expanded edits, background work or global promotion.

## Handoff Gates

Use Verify's evidence boundary and the authoring standard's bounded checks.
For non-trivial C#, API, serialization, assembly, provider or refactor work, read
the [engineering gate](.agents/skills/unity-architecture/references/code-engineering.md)
and apply its change-specific review checklist. Reconcile changed public APIs
with the API ledger and evidence required by the Module Completion Standard.
Keep Debug/Editor usability, fresh-project setup and documentation agreement in
the affected workflow's acceptance checks. Automate repeated setup when useful.
Report implementation, automated checks, real-host verification and deferred
work separately; no checklist substitutes for the requested outcome.
