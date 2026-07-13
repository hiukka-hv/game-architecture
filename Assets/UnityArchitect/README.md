# UnityArchitect framework

This directory contains reusable architecture code shared by multiple games.

## Rule

Do not add game rules, concrete screens, product-specific installers, or project
configuration here. Changes in this directory should improve every project that
consumes the framework.

## Structure

- `Core`: application lifecycle, dependency injection, and modules.
- `Systems`: engine-independent services such as scene, startup, and save.
- `Platforms`: Unity implementations and adapters.
- `GameFlow`: reusable pipeline runtime, scene assets, and generic scene steps.

New game behavior should extend these APIs from `Assets/Game` instead of editing
the framework. This boundary is intentionally suitable for moving to a UPM
package later.
