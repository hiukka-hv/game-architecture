# Module README template

Every module (`Assets/UnityArchitect/Modules/<Module>`), Shell part (`Assets/Game/Shell/...`) and template part keeps
its README in this shape. Sections with nothing to say stay with "None." so a reader knows it was checked.

```markdown
# <Name>

Checked against the code: <date>, commit <hash>.

## Purpose
What it does and what it does not do. Layer: Core, Shell or Template.

## When to use
The needs it answers; when to use something else instead.

## Setup and use
Registration, configs, the smallest working example.

## Flow
The main steps, each with the file that owns it.

## Extending
What a game configures, replaces or adds, and how (config, Replace, Add, Decorate, Prefab Variant).

## Must not break
Behavior other parts rely on, saved data, serialized field names, GUIDs, config paths, public API. Each with the test
that guards it, or "no test".

## Used by
Shell, template and game code that depends on it, and how to find more.

## Decisions
What was decided, why, when.

## Tests
Test classes, how to run them, known flaky tests, what has no test.

## Editor and device
What differs on a device and how to check it there.
```
