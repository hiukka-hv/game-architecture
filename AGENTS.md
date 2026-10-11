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

Choose one route rather than running the full process for every task:

- **Fast** — clear, low-risk, fresh evidence; use a compact implicit Work Order
  for read-only work and validate only the affected surface.
- **Standard** — ordinary diagnosis, architecture, authoring, or code work;
  Codex builds bounded evidence, obtains approval when mutation is requested,
  implements, and runs focused assurance.
- **Deep** — high-risk, conflicting or time-sensitive knowledge, live Unity
  state, external integration, device behavior, or a justified second opinion;
  Codex adds only the capabilities required by those triggers.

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

Keep knowledge explicitly classified as a project fact, validated reusable
pattern, or hypothesis. Never promote a hypothesis without validation. Capture
only non-obvious failures, repeated workflows, clarified invariants, fragile
procedures, reusable solutions, or learning explicitly requested by the user.
Update the existing canonical record and retain its context, decision,
procedure, failure boundaries, evidence, and project-specific assumptions.
Never store secrets, personal paths, transient logs, generated artifacts, or
unverified conclusions.

The `unity-architecture` skill is the canonical owner for project knowledge
capture and retrieval. New or materially updated knowledge records must declare
their type, topics, scope, claim state, confidence, evidence, freshness basis,
verification date, and invalidation conditions. Missing, stale, superseded, or
hypothetical knowledge is navigation only; current repository evidence always
outranks a stored record.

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

## Skill Improvement

After use, compare expected and actual behavior, improve the smallest responsible
instruction/script/reference, and rerun validation. Do not generalize one
unexplained failure. Prefer a small set of composable skills and remove stale
guidance.

Continuous improvement means better decisions from reusable evidence, not more
stored text. Use the learning loop in the skill's `knowledge-capability.md`:
capture a useful lesson, validate its limits, retrieve it on a matching task,
and compare the outcome. Retain beneficial lessons, reconcile contradictions,
and replace or retire obsolete ones within approved scope. An unresolved bug
can teach an evidence boundary without establishing its technical cause or fix.
Do not self-authorize edits, background work, or cross-project promotion in the
name of learning; unchanged tasks need no new knowledge record.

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
- hard-coded policy values and manual reference fields were classified; available
  config/catalog choices, dependent selectors, invalid identities, compatibility,
  and provider/platform extension paths were reviewed;
- documentation and learned knowledge match the implemented behavior;
- the final report distinguishes verified results from work intentionally
  deferred.
