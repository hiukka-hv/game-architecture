# Game project layer

This directory is the editable layer for the current game.

## Structure

- `Runtime/Bootstrap`: feature composition and project installers.
- `Runtime/Flow/Steps`: concrete game-flow behavior.
- `Runtime/Loading`, `Splash`, `Settings`: game features.
- `Runtime/Flow/Steps`: ordered initialization and navigation work.
- `Editor`: project setup and validation tooling.
- `Configs`: ScriptableObject composition and tuning data.

Prefer adding a config asset, flow step, or feature installer here. Only change
`Assets/UnityArchitect` when the improvement is generic enough to reuse in every
project.

## Startup flow

After application composition, all startup work runs through the configured
game-flow pipeline. Add work such as remote config, authentication, catalog
download, or warmup as a `GameFlowStep`, then place it before the step that
depends on its result. The loading phase scope keeps the loading screen visible
for its minimum duration while awaiting every step in that phase.

Choose each step's failure policy in its asset. Keep required boot dependencies
on `Abort` or `Retry Then Abort`; use a continue policy only for optional work
whose absence does not make the next scene invalid.

Splash is optional. Toggle `Enabled` in `SplashConfig`; the Splash phase and
module are skipped when disabled. The boot transition stays covered until the
Loading scene is initialized and visible, then reveals Loading before the
remaining phases continue unchanged.

The boot pipeline prepares the Loading scene before the persistent service
scene, then enters Loading in a separate phase. With Splash enabled, Splash
finishes its exit while the transition covers the screen; only then does the
scene lifecycle exit Splash and enter Loading. Required scene steps use bounded
timeouts and retries. A terminal boot failure keeps the screen covered and
shows the emergency quit overlay.
