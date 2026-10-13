# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Replaces the generic DI-owned EventBus beta API with explicit
  ScriptableObject Event Channel assets.
- Adds Void, Bool, Int, Float, and String event channels plus matching codeless
  listener components.
- Adds Bool, Int, Float, and String runtime Variable assets and compact
  Constant-or-Variable references.
- Adds type-erased runtime value and change subscription access so generic
  adapters can bind built-in and custom Variables without per-property code.
- Adds typed Variable Listener components with optional current-value delivery.
- Adds one-click creation beside unassigned Event Channel, Variable, and
  Variable Reference fields, including cached discovery of custom project
  types and safe content-folder defaults.
- Resets non-serialized runtime values and stale subscriptions safely across
  Play sessions, including Domain Reload-disabled workflows.
- Adds Play Mode subscriber inspection with owner selection, handler identity,
  priority, and no automatic project scanning.
- Prevents listener subscriptions and persistent asset editing outside their
  intended runtime or authoring state, and validates missing Variable
  references directly in the Inspector.
- Preserves deterministic priority, stable dispatch snapshots, idempotent
  subscription ownership, and aggregated subscriber failures.
- Removes the unused Core package dependency.
