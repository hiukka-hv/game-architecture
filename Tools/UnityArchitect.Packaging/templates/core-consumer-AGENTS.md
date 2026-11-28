# Unity Architect Consumer Agent Guide

<!-- Managed by com.unityarchitect.core. The package replaces this file after import; local edits are backed up first. Put project rules in nested AGENTS.md files. -->

## Mission

Build this game on the reusable Unity Architect framework while keeping game
features separate from framework ownership. Project-specific instructions may
be added in nested `AGENTS.md` files closer to the affected game code.

## Required Working Rules

- Read this file and the nearest nested `AGENTS.md` before changing the project.
- User instructions override repository preferences.
- Before editing, state the problem, discuss the proposed solution, and list
  every file that would change. Edit only after the user approves that list.
- Preserve unrelated changes and do not edit Unity-generated directories or
  files such as `Library`, `Temp`, `Logs`, IDE projects, or solution files.
- Treat resolved Unity Architect package contents and `PackageCache` as
  read-only. Diagnose package defects here, then fix and export the next beta
  from the Unity Architect Core project.
- Do not hide consumer-specific patches inside copied framework source.
- Do not control the Unity Editor with mouse or UI automation.

## Architecture Invariants

- Keep dependency direction:
  `Core -> Systems -> Platforms.Unity -> GameFlow -> Game`.
- Keep engine-independent contracts and policies out of Unity platform code.
- Keep Unity adapters, `MonoBehaviour` hosts, Addressables, and main-thread
  behavior inside the Unity platform layer.
- Keep project composition, presenters, content, and game-specific installers
  inside `Game`.
- Bootstrap constructs the application and starts GameFlow. Feature startup
  must not bypass GameFlow.
- Use declared module and installer dependencies for ordering; never rely on
  hierarchy or Inspector component order.
- Make initialization, cancellation, shutdown, repeated disposal, and resource
  ownership explicit. Release owned handles exactly once.
- Keep Unity object access on the main thread and do not block it with
  synchronous waits.

## Validation

- Compile every affected assembly and run focused tests when they exist.
- Compilation proves API compatibility, not lifecycle, rendering, input,
  timing, or performance. Use Play Mode and target-device checks where those
  behaviors matter.
- Report package import or API, dependency, lifecycle, and device failures with
  exact evidence so the Core project can produce the next beta.
