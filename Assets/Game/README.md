# Game project layer

This directory is the editable layer for the current game.

## Structure

- `Runtime/Bootstrap`: feature composition and project installers.
- `Runtime/Flow/Steps`: concrete game-flow behavior.
- `Runtime/Loading`, `Splash`, `Settings`, `Startup`: game features.
- `Editor`: project setup and validation tooling.
- `Configs`: ScriptableObject composition and tuning data.

Prefer adding a config asset, flow step, or feature installer here. Only change
`Assets/UnityArchitect` when the improvement is generic enough to reuse in every
project.
