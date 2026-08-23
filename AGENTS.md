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

## Codex Orchestration

Codex is the single logic owner for repository work. It classifies the request,
selects evidence and tools, activates specialist roles, owns the plan and
approval state, and produces the final result. A specialist is a bounded role,
tool, or optional delegated worker; it is not another controller.

- Only Codex may dispatch work. Specialists must not call, create, or hand work
  to other specialists.
- Keep logical roles separate from execution threads. Run roles inline by
  default, use deterministic tools for repeatable mechanics, and delegate only
  an independent bounded workstream whose benefit exceeds coordination cost.
- Start from one Work Order containing the goal, task kind, risk, knowledge
  state, required capabilities, invariants, exact scope, approval state, and
  validation obligations. Pass bounded evidence from that Work Order instead
  of letting each role rescan the repository.
- Select the cheapest evidence source authoritative enough for the decision:
  verified repository knowledge, focused source or assets, architecture
  manifest queries, Unity MCP live observation, official web documentation,
  then an approved external advisor or connected service.
- External AI is advisory. It cannot define project facts, expand scope,
  authorize mutation, or replace Codex's final reasoning.
- Keep local file, Unity Editor, external write, connection/install, and device
  permissions distinct. Observation permission never implies mutation
  permission.
- Preserve `mutationAuthorized: false` until Codex has produced an exact change
  list and the user has approved the relevant mutation target. Bind that
  approval to the router-computed SHA-256 fingerprint; a changed list requires
  approval again.

Choose one route rather than running the full process for every task:

- **Fast** — clear, low-risk, fresh evidence; Codex handles roles inline and
  validates only the affected surface.
- **Standard** — ordinary diagnosis, architecture, authoring, or code work;
  Codex builds bounded evidence, obtains approval when mutation is requested,
  implements, and runs focused assurance.
- **Deep** — high-risk, conflicting or time-sensitive knowledge, live Unity
  state, external integration, device behavior, or a justified second opinion;
  Codex adds only the capabilities required by those triggers.

## Execution Efficiency

- Unity MCP is not part of the default workflow. Use filesystem automation and
  deterministic repository tools unless the user explicitly re-enables and
  approves Unity MCP for evidence that cannot be obtained another way.
- Batch an approved slice's file edits instead of creating or patching files
  one at a time. Because Codex protects `.agents` in workspace-write mode,
  combine approved `.agents` updates into one narrowly scoped elevated patch.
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

## Working Loop

For beta UPM packaging and fresh-project adoption work, read
`.agents/knowledge/package-beta-rollout-roadmap.md` before selecting the next
module. Treat that file as the canonical rollout order and progress record.

Before adopting, replacing, or broadly migrating to a Unity technology such
as UI Toolkit, DOTS/Entities, Jobs/Burst, a render pipeline, Input System, or
Addressables, read
`.agents/knowledge/unity-technology-adoption-policy.md`. Keep unimplemented
technologies classified as candidates until a bounded consumer proof and the
required runtime or device evidence exist.

1. Inspect the relevant runtime, editor, configuration, scene composition, and
   assembly boundaries before proposing a change.
2. State the invariant being protected and the failure being fixed.
3. Implement the smallest complete change that leaves a clear extension point.
4. Validate in proportion to risk:
   - run source and diff hygiene checks;
   - compile every affected Unity assembly;
   - run focused tests when they exist or when the user requests them;
   - use Play Mode or a device when lifecycle, rendering, input, timing, or
     platform behavior cannot be established by compilation.
5. Update nearby documentation only when behavior or operational workflow
   changed.
6. Capture reusable knowledge using the learning process below.

Do not report a task as complete while the current source has compiler errors,
missing Unity `.meta` files, duplicate GUIDs, broken registrations, or known
partial state.

## Architecture Invariants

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

- Foundation owns cross-genre lifecycle invariants and execution mechanics.
- Reusable modules own independent capabilities and provider boundaries.
- A genre owns reusable genre flow, contracts, safe defaults, and validation.
- A game owns final composition, replacements, extensions, presentation,
  mechanics, content, scenes, and product-specific policy.
- Apply defaults in this order: Foundation, reusable modules, genre, then Game.
  Validate the complete composition before building the service provider.
- Give each extension point one explicit semantic: `Configure`, `Replace`,
  ordered `Add`, or `Decorate`. Do not rely on ambiguous duplicate
  registrations or Inspector order.
- Prefer composition, narrow interfaces, policies, factories, ordered steps,
  and presenters over a large virtual base application or genre class.
- Keep lifecycle ownership, cancellation, cleanup, dependency validation,
  resource release, and visual handoff non-overridable unless a narrower
  verified contract preserves the invariant.
- Keep reusable logic in versioned packages. Keep copied starter content thin
  and project-owned so package updates do not overwrite game customization.
- Require a consumer proof that replaces at least one default policy, one
  gameplay implementation, and one presentation without modifying package
  source before calling a genre template reusable.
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

A mature module should normally provide:

- clear runtime contracts and ownership;
- validation and actionable failure messages;
- explicit composition and dependencies;
- lifecycle-safe initialization and shutdown;
- an Editor workflow for configuration, discovery, and validation when useful;
- a mobile-friendly Runtime Debug surface only when recurring on-device
  inspection or adjustment is genuinely useful;
- Architecture Dashboard integration for project-wide validation when useful;
- a clear fresh-project adoption path with minimal hidden setup;
- concise operational documentation.

Before calling a module complete, read
.agents/knowledge/public-api-verification-standard.md and reconcile every
project-authored public API with
.agents/knowledge/module-public-api-coverage-ledger.md. Each API must have an
explicit evidence classification. Registration, compilation, test-file
presence, and a coverage percentage do not by themselves prove an API's
behavior. Update the ledger after each bounded module slice so its verified,
device-pending, and uncovered limits remain current.

Keep each Runtime Debug provider in its own file under
`Assets/Game/Runtime/Debugging/Pages`. Shared debug helpers belong in the parent
`Debugging` directory. Do not recreate a single provider god file.

## Module Adoption Review

Every module review must explicitly evaluate how easily the module can be
imported and used in a new project. Classify the module as zero-configuration
infrastructure, configured system, content-authoring workflow, or
provider/platform adapter, then review only the setup surface appropriate to
that category.

- Identify every required package, assembly reference, module dependency,
  installer, configuration asset, scene object, Addressable entry, catalog
  registration, provider, and platform setting.
- Prefer a useful default path that works after the minimum explicit setup.
  Avoid hidden hierarchy order, Inspector order, magic names, and undocumented
  manual registration.
- Check first-use validation and error messages from the perspective of a user
  importing the module without knowledge of its implementation.
- Add an Editor workflow when setup requires repeated, multi-asset, cross-system,
  or error-prone actions such as creating an asset, assigning an address,
  generating an identifier, and registering it in a catalog.
- Do not add a custom Editor merely to wrap a few clear Inspector fields or a
  one-time composition call. Record that no Editor tool is needed when the
  default Inspector and concise setup documentation are sufficient.
- Setup operations should be discoverable, idempotent, Undo-aware, safe to
  rerun, and able to detect existing assets or registrations instead of
  producing duplicates.
- Keep provider credentials and platform-console work explicit; Editor tools
  may validate local configuration but must not pretend external setup is
  complete.
- Document the shortest working setup path and any optional advanced path.

The review result must state the adoption status, the Editor-tool decision and
its reason, and any remaining manual steps before the module is ready for a new
project.

## Editor Tool Rules

- Before designing or changing a non-trivial Editor workflow, read
  `.agents/knowledge/editor-authoring-workflow-standard.md`. When the task
  includes slow or repeated Editor UI work, also read
  `.agents/knowledge/editor-ui-performance-boundary.md`.
- Editor tools must improve a real authoring or diagnostic workflow.
- Do not create an Editor tool merely because a module exists. Prioritize
  Systems/content modules with meaningful app-level configuration, discovery,
  batch editing, or cross-asset validation.
- Infrastructure modules with only a few direct fields should use Unity's
  default Inspector. When runtime interaction is genuinely needed, put it in
  Runtime Debug instead of adding a custom Editor surface.
- Disable mutating Editor operations during Play Mode when they could race
  runtime storage or scene state.
- Use `SerializedObject`, `SerializedProperty`, and Undo for asset edits.
- Validate cross-asset relationships, not only individual fields.
- Make errors actionable and identify the affected asset or address.
- Keep touch/device operations in Runtime Debug; keep asset authoring in Editor
  windows and inspectors.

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

Treat knowledge as one of three states:

1. **Project fact** — verified directly from code, assets, configuration, or a
   successful build.
2. **Reusable pattern** — verified by implementation and validation, with
   project-specific assumptions separated from the general rule.
3. **Hypothesis** — plausible but not yet validated.

Never present or store a hypothesis as a reusable rule. Mark uncertainty and
identify the validation needed to promote it.

Capture knowledge when at least one condition applies:

- a non-obvious failure was diagnosed;
- a workflow has been repeated or is likely to recur;
- an architectural invariant was clarified;
- a fragile tool/API sequence required discovery;
- a solution has value across modules or projects;
- the user explicitly asks the agent to learn it.

Before writing new knowledge, search existing repository guidance and installed
skills. Update the canonical source instead of duplicating it.

Useful knowledge records should state:

- problem and context;
- invariant or decision;
- reusable procedure;
- failure modes and boundaries;
- validation evidence;
- project-specific assumptions that must not be generalized.

Do not store secrets, credentials, personal paths, transient logs, generated
artifacts, or unverified conclusions as knowledge.

## Skill Development Lifecycle

When knowledge becomes procedural and reusable, develop it as a skill:

1. Collect concrete successful and failed examples from real work.
2. Separate reusable workflow from project-specific reference material.
3. Define clear trigger language: what the skill does and when it should load.
4. Keep `SKILL.md` concise and imperative.
5. Put deterministic repeated operations in `scripts/`.
6. Put detailed domain knowledge in `references/` and load it only when needed.
7. Include assets only when the skill produces or consumes them.
8. Validate scripts by running them and validate the skill structure with the
   available skill validation tooling.
9. Forward-test complex skills on realistic tasks without leaking the expected
   answer.
10. Promote a skill for cross-project use only after its assumptions and
    limitations are explicit.

Use these locations:

- `.agents/knowledge/` for verified project knowledge that does not yet justify
  a skill;
- `.agents/skills/` for repository-owned skill candidates and project-specific
  skills;
- the personal Codex skills directory for reusable cross-project skills, only
  when the user authorizes installation or promotion outside this repository.

Do not create a skill for a one-off fact, generic programming knowledge, or a
procedure that is shorter and clearer as normal project documentation.

## Skill Improvement

After a skill is used:

- compare expected and actual behavior;
- record where the skill lacked context, chose a fragile path, or required
  manual recovery;
- improve the smallest relevant instruction, script, or reference;
- rerun validation;
- avoid adding broad rules from a single unexplained failure.

Prefer a small set of strong, composable skills over many overlapping skills.
Remove stale guidance when the architecture or toolchain makes it incorrect.

## Change Review Checklist

Before handing off:

- affected layers and dependencies remain valid;
- initialization and shutdown remain deterministic;
- cancellation cannot leave partial state or leaked ownership;
- scene and service composition still has one clear owner;
- Debug and Editor tools remain usable and scoped;
- fresh-project adoption is clear and repeated setup is automated when useful;
- new C# files have unique Unity `.meta` files;
- affected assemblies compile;
- changed public API surfaces are reconciled with the public API coverage
  ledger and have proportionate contract, lifecycle, integration, Editor, or
  device evidence;
- documentation and learned knowledge match the implemented behavior;
- the final report distinguishes verified results from work intentionally
  deferred.
