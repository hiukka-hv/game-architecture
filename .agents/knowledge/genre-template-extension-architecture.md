---
knowledgeType: decision
topics: genre templates, ownership, composition, consumer proof
scope: reusable genre architecture; campaign progress belongs to the Foundation checkpoint
claimState: approved
confidence: high
verifiedAt: 2026-09-05
evidence: approved ownership rules, bounded source audit, and reconciliation with the Foundation verification checkpoint; dated runtime evidence below is historical
freshness: policy-bound
invalidatedBy: changed genre contracts, approved ownership or reuse gates, new consumer evidence, or a newer Foundation checkpoint
---

# Genre Template Extension Architecture

## Status and evidence boundary

This is the user-approved target architecture for reusable game genres as of
2026-08-22. The 2026-09-05 source audit still found no `Genres` package or genre
consumer proof. Read the [Foundation checkpoint](foundation-module-verification-checkpoint.md)
for progress: it records local gates through Campaign 5D2 and Campaign 6 as the
first incomplete slice. This reconciliation does not advance a campaign or
rerun Unity. The architecture manifest remains stale, and provider, visual,
input, performance, and device boundaries remain deferred where recorded.

The following paragraphs preserve the dated 2026-08-22 host evidence. They are
not a claim that all current modules or application workflows are verified.

Phase 1 now has one verified Game-owned application composition root. The
Foundation `UnityApplicationBootstrap` remains the lifecycle host and invokes
only `GameApplicationCompositionRoot`; project `GameFeatureInstaller`
contributions declare `InstallAfter` relationships that are validated and
topologically sorted before the service provider is built. The Bootstrap scene
retains `GameFlowRunner` as its sole startup owner. Current-source compilation
completed with zero errors and warnings, and the focused Game Edit Mode contract
suite passed 7/7 on 2026-08-22.

The real startup-and-shutdown proof passed 1/1 on 2026-08-22. It traversed
Bootstrap, Splash, Loading, Persistent, and Menu; verified that Menu became the
active scene, Persistent and Menu were initialized, Bootstrap, Splash, and
Loading were released, and the final transition was revealed; then shut the
application down and verified that Menu and Persistent were both released.
Foundation now creates and activates a reserved neutral runtime scene during
shutdown when the initial Bootstrap scene has already been released. This
preserves Unity's last-loaded-scene invariant without moving game content,
services, or provider state into the neutral scene. Those application-host
proofs are complete. Master Phase 1A Foundation Runtime now uses a bounded
readiness audit: a module must have coherent ownership, dependencies, naming,
lifecycle boundaries, minimum setup, and compilation before entering a real
consumer slice. Exhaustive public-API verification is progressive evidence
rather than a prerequisite for starting Phase 1B, but a module cannot be
marked `Runtime Verified` until the verification standard is satisfied. The
earlier statement that module integration had not started is superseded by the
Foundation checkpoint; do not use this historical paragraph to select work.

The proof is an Edit Mode test that enters Play Mode. Unity Test Framework
persisted the current one-test passing result, but the filesystem automation
callback did not survive the Play Mode domain reload and its outer request
timed out. Treat the exact, current NUnit result as composite runtime evidence,
not as a successful automation-bridge terminal result.

Treat the ownership and extension rules below as approved project decisions.
Do not describe a genre package or starter as implementation-verified until a
consumer project proves the required replacement and extension paths without
modifying package source.

## Purpose

Build game products through four layers:

```text
Foundation -> Reusable Modules -> Genre Template -> Game Product
```

Foundation supplies stable execution and lifecycle mechanics. A genre template
supplies a working genre flow with safe defaults. A game product selects that
genre and changes only its product-specific composition, policies,
presentation, mechanics, and content.

The dependency direction is:

```text
Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game
```

No lower layer may reference a higher layer. In particular, a genre package
must not reference `Assets/Game` or a product assembly.

## Layer ownership

### Foundation

Foundation owns cross-genre invariants:

- application construction, initialization, start, shutdown, and disposal;
- dependency injection and module dependency ordering;
- cancellation, failure, retry, timeout, and cleanup mechanics;
- startup GameFlow execution and progress reporting;
- Unity bootstrap, scene ownership, transitions, and visual handoff;
- validation that protects those invariants.

Foundation must not know whether a product is Puzzle, Idle, Runner, RPG, or
another genre.

### Reusable modules

Modules own independent capabilities such as Save, Audio, Scene, Transition,
Analytics, Localization, Remote Config, and provider adapters. They expose
narrow contracts and useful defaults without selecting product policy.

### Genre template

A genre owns reusable behavior shared by products of that genre:

- genre session lifecycle and state transitions;
- contracts for mechanics, progression, admission, results, and presentation;
- safe default policies that make the genre usable with minimum setup;
- ordered extension points and composition validation;
- focused Editor support and package tests when the workflow justifies them.

A genre does not own a product's level mechanics, art, content, economy,
monetization rules, or branded presentation.

### Game product

The Game layer owns:

- the final application composition and provider selection;
- replacement policies, factories, adapters, presenters, and views;
- game-specific flow steps and feature modules;
- mechanics, levels, progression rules, rewards, and monetization;
- project config assets, Prefab Variants, scenes, art, audio, and content.

## Composition order

Apply composition in one deterministic order:

1. Foundation defaults.
2. Reusable module defaults.
3. Genre defaults.
4. Game replacements.
5. Game extensions and decorators.
6. Complete composition validation.
7. Service-provider construction.
8. Application start.

No product replacement may occur after the service provider has been built.
Missing required contracts, ambiguous replacements, duplicate identifiers,
dependency cycles, and invalid extension order must fail before application
startup.

## Extension semantics

Every public extension point must declare exactly one semantic.

### Configure

Use project-owned configuration data to tune an existing implementation.
Configuration must validate complete input before mutating runtime state.

### Replace

Replace exactly one default implementation of a narrow contract, for example a
play-admission policy, level-session factory, or result presentation. A
required replace-one contract must resolve to exactly one implementation after
composition.

### Add

Add multiple contributors, observers, or steps. Add-many extensions must have
explicit identifiers and declared dependencies or ordering. Registration,
hierarchy, Script Execution, and Inspector order are not valid dependencies.

### Decorate

Wrap a contract to add behavior such as telemetry, caching, or persistence.
Decorator order must be explicit and validated.

Prefer these semantics, narrow interfaces, policies, factories, and ordered
steps over broad inheritance. Abstract base classes remain appropriate only
for small, stable template methods such as a flow step or transition visual.

## Non-overridable boundaries

A game must not bypass or broadly override:

- application lifecycle ownership;
- shutdown and cancellation propagation;
- module dependency validation;
- resource commit and exactly-once release;
- failure cleanup after ownership changes;
- startup GameFlow execution semantics;
- scene ownership and transition commit boundaries;
- the requirement to keep a valid visual owner during visible transitions.

A narrower extension contract may vary behavior only when it preserves these
invariants and defines validation and cleanup explicitly.

## Package and starter boundary

Reusable logic that must receive future fixes belongs in a versioned package.
Project-owned assets and product content belong in `Assets/Game`.

A genre should normally ship as two artifacts:

1. A genre package containing contracts, flow coordinators, safe defaults,
   validation, and reusable code.
2. A starter or package sample containing thin scenes, prefabs, config assets,
   and an example Game composition that are copied into `Assets/Game` once.

Package sources are read-only to a consumer. The game creates its own config
assets, Prefab Variants, presenters, and scenes instead of editing package
assets. Keep copied starter logic thin because it does not receive package
updates automatically.

Do not create generic `Custom` or `Overrides` folders. Put each game
implementation under its actual owner. Feature-exclusive runtime, config,
presentation, prefab, scene, art, audio, Editor, and test content stays under
`Assets/Game/Features/<Feature>`.

## Puzzle reference scenario

Puzzle is the first reference genre, not a Foundation responsibility.

Its reusable session flow may own:

```text
Menu -> Start request -> Admission -> Gameplay session
     -> Won/Lost/Aborted -> Result -> Next/Retry/Menu
```

The application startup flow remains separate:

```text
Bootstrap -> Loading -> Persistent -> Menu
```

Puzzle supplies contracts for play admission, attempt reservation, level
session creation, progression, outcome, and result presentation. It may supply
an allow-all admission policy and default presentation as safe defaults.

A game with limited lives replaces the admission policy and uses a reservation
that commits only after gameplay starts. Cancellation or failed scene entry
releases the reservation so a failed transition does not consume a play
attempt.

Level mechanics remain game-owned. Match-3, sorting, merging, and other level
sessions implement the genre lifecycle contract and report only a stable
outcome such as Won, Lost, or Aborted. The genre then owns the reusable result,
retry, next-level, and menu transitions.

## Reuse completion gate

A genre template is reusable only after a consumer proves all of the following
without modifying Foundation, module, or genre package source:

- replace one default product policy;
- replace one gameplay/session implementation;
- replace or extend one presentation;
- add one ordered feature or session extension;
- retain deterministic startup, cancellation, failure cleanup, and shutdown;
- update the genre package without overwriting consumer-owned assets.

Until that proof exists, report the genre as an approved target design or an
implemented starter, not as a verified reusable template.

## Current implementation sequence

The detailed module ownership, real-task campaigns, API coverage gates, and
upgrade/new-module change control are defined in the
[Foundation module verification campaign plan](foundation-module-verification-campaign-plan.md).

Foundation integration is already in progress. Its checkpoint, not a copied
sequence here, owns the first incomplete slice and remaining reference-app,
provider, and device gates. User-directed agent improvements currently take
priority; this document does not authorize resuming campaign work.

After those prerequisites and explicit genre-scope approval:

1. Define the explicit Configure, Replace, Add, and Decorate composition APIs.
2. Implement the Puzzle genre contracts and session coordinator.
3. Produce the Puzzle starter with a complete Menu, Gameplay, Win/Lose,
   Retry, Next, and Menu loop.
4. Validate a consumer with limited lives, different level mechanics, and
   different presentation without package-source changes.
5. Promote only consumer-proven patterns into additional genre templates.
