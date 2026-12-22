# Making an Editor tool

## When

A menu item, a window, an Inspector drawer, a picker or a command that changes assets for the developer.

## What already exists

- Pickers and drawers: [Inspector](../../Assets/UnityArchitect/Modules/Inspector/README.md), [Inspector Fields](../InspectorFields.md)
  (E1–E4, `IdListPropertyDrawer`).
- Editor commands agents run: `IUnityAutomationCommand`
  ([Automation](../../Tools/UnityArchitect.Automation/README.md#editor-commands)).
- Tools that write several records as one step with Undo: the Scene Authoring wizard, Create Popup, Game Setup.

## Where

The owner's `Editor` folder (D26); Game code in `UnityArchitect.Game.Editor` (C14), a module's in its own Editor
assembly; menu items under `Tools > Unity Architect > <Area>`.

## Steps

1. Look for an existing tool or command first.
2. Validate everything before writing anything; write all records as one step with Undo, and stop with a message
   that names the rule code when the input breaks a rule.
3. A tool that changes assets also exposes an `IUnityAutomationCommand` (a top-level type, a lowercase dotted name)
   so an agent runs the same code the developer does.
4. Editor-only settings live under `Editor` (D26); a picker for a new kind of id follows E4.
5. Tests for the tool's validation and its command; `find_tests.py`; `check_source.py`.

## Rules

B1, B2, B5, C14, D26, E1–E4.

## Check before handing over

- The command runs through `unity_automation.py --command` and reports the rule codes it checks.
- Undo restores everything the tool wrote.
