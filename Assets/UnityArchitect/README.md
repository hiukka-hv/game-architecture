# UnityArchitect framework

This directory contains reusable architecture code shared by multiple games.

## Rule

Do not add game rules, concrete screens, product-specific installers, or project
configuration here. Changes in this directory should improve every project that
consumes the framework.

## Structure

- `Core`: application lifecycle, dependency injection, and modules.
- `Systems`: engine-independent services such as scene, resource, save, audio,
  and input.
- `Platforms`: Unity implementations and adapters.
- `GameFlow`: reusable pipeline runtime, scene assets, and generic scene steps.

Game startup orchestration belongs to `GameFlow`. New initialization work should
be represented by a `GameFlowStep` so its ordering remains visible and editable
in the pipeline asset.

Scene preparation and presentation are separate lifecycle stages. Loading and
preparing a scene initializes its scene scope, services, views, and presenters
without activating presenter behavior. Making it the active scene enters its
views; replacing or unloading it exits those views before shutdown.

Every `GameFlowStep` also owns an explicit failure policy: abort, continue,
retry then abort, or retry then continue. Retry delays use unscaled time.
`IGameFlowFailureHandler` is the extension point for logging, telemetry, or a
project-specific recovery screen.

Steps may define a per-attempt timeout. A timeout cancels that attempt and then
passes through the same retry/continue/abort policy as any other failure.

A phase may reference a `GameFlowCondition`. Conditions are evaluated before
the phase scope is entered; a false result skips only that phase and execution
continues with the next phase. Condition errors abort the pipeline so required
work cannot be skipped silently.

New game behavior should extend these APIs from `Assets/Game` instead of editing
the framework. This boundary is intentionally suitable for moving to a UPM
package later.
