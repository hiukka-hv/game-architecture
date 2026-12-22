# Adding a config or a tuning value

## When

A value someone will tune (a delay, a price, a count, an id), a new config asset, or a game's own value for a core
or template config.

## What already exists

- Service configs a game edits in place: `Shell/Persistent/Configs/Services/<Module>` ([Naming](../Naming.md#configs)
  D25); configs several scenes read: `Shell/Shared/Configs` (D24).
- Replacing a shell or template config: the game's asset of the same type in its feature set's **Configs**; an
  installer reads it with `GameConfigOverrides.Resolve(own)` (`DebugFeatureInstaller`, `GameApplicationCompositionRoot`).
- Values changed without a release: [Remote Config](../../Assets/UnityArchitect/Modules/RemoteConfig/README.md).
- Pickers for ids, keys, routes and addresses: [Inspector Fields](../InspectorFields.md).

## Where

The `Configs` folder of the part that reads it (D23), grouped by system when there are several (D28); a template's
tuning values in `Configs/Settings` (D27); Editor-only settings under `Editor` (D26).

## Steps

1. Find the part that reads the value. When it has a config, add a field there (D23); a value only another part
   reads goes to that part's config.
2. A new config: a `ScriptableObject` named `<Purpose>Config` (D8) in the reader's `Runtime`, with
   `[CreateAssetMenu]`, each field serialized with a `Tooltip`, ids through their picker attribute (E1–E3).
3. Defaults in the core and the template stay generic; the value a game needs goes in the game's own asset (A2).
4. Create the asset with `asset.create` in the owner's `Configs`, its values with `asset.set` (B5). The part reads
   it through a serialized field of the asset that owns it (its installer, or a definition such as a level mode),
   set with `asset.set` and a `reference`, and through `GameConfigOverrides.Resolve` when a game may replace the
   whole config.
5. A game's value: its own asset of the same type in its feature set's **Configs**; never edit a package config
   (C12).
6. A value to change live: a Remote Config key with the config value as its default.
7. The tests from `find_tests.py`, then `check_source.py` (E1 warnings name id fields without a picker).

## Rules

A2, B5, C8, C12, D8, D23–D28, E1–E4, H1.

## Check before handing over

- The value has one home: no copy of it in code or in a second config.
- The game's asset, not the core's or template's default, holds the game's value.
