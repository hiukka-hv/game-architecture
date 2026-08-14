# Unity Architect Beta Package Rollout Roadmap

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
30. AppLovin MAX Integration

These packages provide shared SDK bridges without feature policy. Expected
package identities are `com.unityarchitect.integration.firebase` and
`com.unityarchitect.integration.applovin-max`.

### Optional provider adapters

31. Privacy App-Owned
32. Privacy AppLovin MAX
33. Advertising AppLovin MAX
34. Analytics Firebase
35. Remote Config Firebase

Base contracts must not force consumers to install optional provider SDKs.

### Final system

36. Diagnostics
37. Full integration and device testing

Diagnostics comes last so it can observe the final system. Game-specific debug
pages remain owned by the Game project.

## Current progress

Verified progress as of 2026-08-14:

- Packages 1 through 22 have been exported and imported into Puzzle.
- Audio is currently `com.unityarchitect.audio@0.1.0-beta.4`.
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
- The current package is **Privacy** (step 23).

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
- Do not require closing Puzzle merely to update a package; reimport the local
  package when Unity does not detect external package source changes.
- Do not control the Unity UI on the user's behalf.
- Preserve unrelated changes and do not commit unless explicitly requested.
- The architecture manifest may be stale while the user retains ownership of
  manual export. In that state, label it stale and use bounded direct source
  evidence rather than treating old manifest data as current fact.
