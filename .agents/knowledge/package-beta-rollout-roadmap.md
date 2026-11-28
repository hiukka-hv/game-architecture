---
knowledgeType: archived
topics: package rollout, puzzle, historical
scope: retired Puzzle package-consumer campaign
claimState: archived
confidence: medium
verifiedAt: 2026-08-22
evidence: dated package validation and user-retired workflow recorded below
freshness: manual
invalidatedBy: changed owning source, contracts, versions or contrary observations; reconcile before reuse
---

# Unity Architect Beta Package Rollout Roadmap (Archived)

## Record authority

Metadata reconciled on 2026-10-14; the verification date belongs to the
historical evidence, not a current consumer run. This retired Puzzle plan does
not govern the separate [Foundation distribution plan](../../Documentation/History/FoundationDistributionPlan.md).

## Current status

The separate Puzzle consumer workflow has been retired by user decision. The
current product is developed directly in this repository through `Assets/Game`
against the source modules in `Assets/UnityArchitect`. Do not recreate or
continue the Puzzle consumer, and do not select another rollout item from this
record unless the user explicitly resumes package-consumer validation.

The remaining sections preserve the approved rollout order and historical
validation evidence. References to Puzzle below describe that completed or
deferred historical consumer work; they are not current implementation steps.

## Context and decision

This is the canonical project-specific rollout order for moving Unity Architect
from the Core project into the Puzzle Foundation consumer through local UPM
packages. The order was explicitly approved by the user. Do not infer the next
package from folder order, package configuration order, or whichever module was
edited most recently.

The invariant is to validate packages by dependency layer, one module at a
time. Core owns package source and exports; Puzzle imports packages, performs
consumer setup and tests, and reports failures back to Core. Do not patch
package source inside Puzzle.

## Approved order

### Foundation

1. Core
2. Bootstrap
3. Scene
4. GameFlow
5. MVP
6. Logging
7. Threading
8. Resource
9. UI Navigation

### Runtime infrastructure

10. Transition
11. Lifecycle
12. Time
13. Events
14. Scheduling
15. Pooling

### Local and device systems

16. Save
17. Input
18. Haptics
19. Quality
20. Audio
21. Network
22. Localization

### Business and engagement contracts

23. Privacy
24. Analytics
25. Advertising
26. IAP
27. Local Notifications
28. Remote Config

### Shared SDK integrations

29. Firebase Integration

Firebase provides a shared SDK bridge without feature policy. Its expected
package identity is `com.unityarchitect.integration.firebase`.

### Optional provider adapters

30. Privacy App-Owned
31. Advertising AppLovin MAX
32. Advertising AdMob
33. Analytics Firebase
34. Remote Config Firebase

By explicit user decision on 2026-08-15, Advertising AppLovin MAX and
Advertising AdMob are promoted as the current Advertising work before returning
to Analytics. Each advertising-provider package bundles its own shared SDK
initialization and Advertising consent service; there is no standalone
AppLovin integration or provider-specific Privacy package. AdMob remains an
additional provider adapter and does not change the provider-neutral package
order above.
Use
[advertising-provider-sdk-integration.md](advertising-provider-sdk-integration.md)
for the verified SDK, callback, package-boundary, and validation decisions.
Do not mark these provider packages complete until their local UPM imports,
callback tests, Puzzle flows, and required device checks pass.

Base contracts must not force consumers to install optional provider SDKs.

### Final system

35. Diagnostics
36. Full integration and device testing

Diagnostics comes last so it can observe the final system. Game-specific debug
pages remain owned by the Game project.

Privacy App-Owned and Diagnostics remain required rollout entries. Until their
package definitions exist, `Tools/UnityArchitect.Packaging/catalog-policy.json`
tracks them as pending packages that must be resolved before a stable release.

Package acceptance evidence is keyed by package identity, version, dependency
set, and source hash. Packages 1-22 do not need a broad repeat review while all
four values remain unchanged. A changed source hash, version, or dependency
invalidates only that package and its affected dependents; consumer and device
evidence is rerun according to the affected behavior rather than folder order.

## Current progress

Verified progress as of 2026-08-22:

- Packages 1 through 22 have been exported and imported into Puzzle.
- Foundation lifecycle hardening re-exports Bootstrap as
  `com.unityarchitect.platforms.unity.bootstrap@0.1.0-beta.7` and GameFlow as
  `com.unityarchitect.gameflow@0.1.0-beta.4`. Current-source compilation of all
  six affected runtime, Editor, and test assemblies reports zero errors and
  warnings. The focused Bootstrap and GameFlow Edit Mode suites pass 12/12,
  both package exports verify, the packaging suite passes 44/44, Architecture
  Doctor passes 9/9 with a fresh manifest, and architecture evaluation passes
  6/6. Puzzle reimport and Play Mode/device shutdown evidence remain pending;
  affected Bootstrap/GameFlow consumer evidence is therefore not current yet.
- Audio is currently `com.unityarchitect.audio@0.1.0-beta.5`.
- Audio Play/Stop validation passed for SFX, music fade-in/fade-out, Addressable
  handle release, state restoration, and shutdown cleanup.
- Network is `com.unityarchitect.network@0.1.0-beta.3`; package inspection,
  config-driven composition, endpoint monitoring, HTTP 204 response, and Play
  Mode validation passed in Puzzle.
- Localization is `com.unityarchitect.localization@0.1.0-beta.6`; package
  import, typed localization authoring, CSV/translation tooling, Inspector key
  selection, and deduplicated TMP fallback glyph coverage were validated in
  Puzzle. Visual font quality and target-device memory remain device QA work.
- Feature Flags and Entitlements were removed from Core and will not be
  exported as standalone packages.
- Privacy base remains exported as `com.unityarchitect.privacy@0.1.0-beta.4`
  for app-owned privacy workflows. Advertising consent is now separate and
  does not depend on this package.
- Advertising base is exported as
  `com.unityarchitect.advertising@0.1.0-beta.25`, MAX as
  `com.unityarchitect.advertising.applovin-max@0.1.0-beta.17`, and AdMob as
  `com.unityarchitect.advertising.admob@0.1.0-beta.10`. Core consent ownership,
  live consent gating, assemblies, package verification, and the SDK-enabled
  Puzzle consumer compilation pass. Puzzle owns explicit MAX, AdMob Rewarded,
  Rewarded Interstitial, and Native-overlay test paths. The new Play Mode
  interactions and real MAX/Google SDK behavior still require their consumer
  and target-device checkpoints before Advertising is marked complete.
- Analytics base is exported as
  `com.unityarchitect.analytics@0.1.0-beta.3`. Core validation covers bounded
  pre-initialization queueing, initialization retry retention, single-flight
  batch and lifecycle flush, runtime collection changes, immutable default
  properties, and sent/dropped snapshot accounting. The 9 focused Analytics
  tests, all affected assembly builds, and package verification pass; Puzzle
  import and Play Mode lifecycle validation remain pending.
- Shared Firebase Integration is exported as
  `com.unityarchitect.integration.firebase@0.1.0-beta.5`, and the Analytics
  adapter as `com.unityarchitect.analytics.firebase@0.1.0-beta.7`. Common
  Firebase App/EDM4U/UniTask requirements are owned by Integration; the Analytics
  adapter owns only Firebase Analytics and changes only
  `AnalyticsStorage` consent. Both packages verify in Core and await Puzzle
  import plus real Firebase/device validation.
- SDK modules declare EDM4U in their own `package-requirements.json` using the
  official clean Git UPM URL. Package Setup deduplicates identical URLs by
  package name, selects the highest stable recommended minimum, and writes the
  unchanged URL directly to the consumer manifest; Unity locks the resolved
  revision in `packages-lock.json` and no dependency wrapper is used.
- Remote Config base and its Firebase adapter are exported and verified as
  `com.unityarchitect.remote-config@0.1.0-beta.2` and
  `com.unityarchitect.remote-config.firebase@0.1.0-beta.2`. The base package
  now declares Newtonsoft JSON explicitly and owns validated JSON values,
  logical-to-platform provider-key mapping, explicit optional Variable output,
  and the module-scoped Manager workflow. Cache persistence is now optional per
  module instance and no longer requires Save service/module resolution when
  disabled. Save owns the shared parameterless `[SaveKey]` drawer and common
  generation action; Remote Config only annotates its cache string. Manager
  mutation now includes confirmed removal and filtered-safe drag reorder, while
  the config Inspector navigates into the single Manager workflow. Firebase
  maps String, Boolean,
  Integer/Number, and JSON to its supported provider formats. Catalog
  validation, generated package verification, affected assembly compilation,
  and the current 20/20 focused base tests pass at source hash
  `454aaf00ccb77d30661fd170697361c23e40931a07903bff41a6b2dba27139bc`;
  the prior 22/22 base-plus-Firebase result remains the provider-local evidence.
  Fresh-project Manager layout, actual
  Firebase fetch/activate, console configuration, and target-device validation
  remain pending; Puzzle adoption is intentionally deferred by the user.
- IAP is exported and deterministically verified as
  `com.unityarchitect.iap@0.1.0-beta.6` with Unity IAP `5.4.2`, explicit
  project-owned fulfillment, bounded callbacks, and no direct UniTask
  dependency. The IAP Manager now embeds compact Catalog authoring, inline
  validation, debounced discovery, and concrete asset or fail-closed project
  script creation for purchase processing and optional server verification.
  Product rows use standard independent Unity foldouts, keep their compact
  summaries visible, and reorder through drag handles instead of Up/Down
  controls; dragging is disabled while search filtering hides entries. Generated
  implementations remain `Deferred` until Game-owned logic is implemented. The
  affected Editor and test assemblies compile with zero warnings and errors. The
  prior beta.4 source passed all 18 focused Edit Mode tests; the beta.5 batch
  rerun stalled in Unity Test Runner at `RunStarted` before executing tests and
  remains an explicit validation retry. Puzzle now needs a local package refresh
  plus Manager foldout and drag-reorder validation for beta.6.
  Real-store sandbox, restore, interruption, backend idempotency, and
  target-device validation remain pending.
- Local Notifications is exported and deterministically verified as
  `com.unityarchitect.local-notifications@0.1.0-beta.6`. Beta.6 refreshes the
  visible schedule fields, row summary, and validation immediately when the
  schedule type changes. Beta.5 replaces
  schedule range sliders with numeric fields, clamps bounded date/time
  segments, and preserves negative Delay values as an immediate validation
  error. Beta.4 fixed the
  segmented Delayed/Scheduled date-time drawer so captions no longer consume
  or overlap numeric inputs while serialized range/minimum constraints remain
  active. The package also includes beta.3's template-owned
  Daily, Delayed and Scheduled presets while retaining explicit Runtime
  schedules, a four-type Create workflow, compact independent foldout rows,
  stable cross-platform Group authoring, and a dedicated Template Inspector.
  Beta.6 Editor and test assemblies build sequentially with zero
  warnings/errors, and package export verifies 74 files. Its focused suite now
  contains 21 tests, including negative and out-of-range Delay coverage; the
  previous interactive beta.3 run passed all 19 tests, but beta.5 execution is
  pending because Core is currently closed. The live Console, numeric-entry UI,
  Puzzle import, permission UI, delivery, tap payload, reboot, timezone, icons,
  exact scheduling, and target-device validation remain pending.

Update this section after a package finishes consumer validation. The next
package is always the first unfinished item in the approved order; do not skip
ahead without an explicit user decision.

## Per-package beta loop

For each package:

1. Review Core source, API, dependencies, lifecycle, Editor tooling, and
   fresh-project adoption read-only.
2. State the problem and exact change list.
3. Wait for explicit user approval.
4. Make changes only in Core within the approved list.
5. Compile every affected assembly and run focused/package tests.
6. Export and verify `0.1.0-beta.N` as a local UPM package.
7. Import or reimport it in Puzzle without copying package source into Assets.
8. Validate setup UI, consumer compilation, Play Mode, shutdown, and device
   behavior when the feature requires it.
9. Route every consumer failure back to Core and increment the beta version.
10. Publish `1.0.0` only after import, API, dependency, lifecycle, and device
    validation are stable.

## Boundaries

- Both current projects use Unity `6000.3.12f1`.
- Prefer local UPM references during beta iteration.
- Keep Git dependency browsing and installation separate: documentation opens
  the repository or Releases page, while UPM installs an immutable release tag
  when one exists. Use a commit SHA only when no trusted immutable tag exists;
  do not ship an unpinned branch or HEAD without an explicit product decision.
  EDM4U's official clean `?path=upm` URL is the approved exception; treat its
  declared stable version as a minimum and rely on `packages-lock.json` for the
  resolved revision. Migrate existing SHA pins during the owning package's next
  beta instead of interrupting the active rollout.
- Do not require closing Puzzle merely to update a package; reimport the local
  package when Unity does not detect external package source changes.
- Do not control the Unity UI on the user's behalf.
- Preserve unrelated changes and do not commit unless explicitly requested.
- The architecture manifest may be stale while the user retains ownership of
  manual export. In that state, label it stale and use bounded direct source
  evidence rather than treating old manifest data as current fact.
