# Adding a config or a tuning value

## When

A value someone will tune (a delay, a price, a count, an id), a new config asset, or a game's own value for a core
or template config.

A value belongs in a config when someone may want it different without new code (H11):

| In a config | In code, as a named constant |
| --- | --- |
| Times, delays, speeds, curves, sizes, offsets, colors | Limits and tolerances an algorithm rests on |
| Sprites, sounds, effects, vibration | Values fixed by a platform or a file format |
| The format of a text shown with a number, with its placeholders in the `Tooltip` | Object and shader property names |
| The order of steps, which are on, from which level | |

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

1. Decide the field from the kind of change, not from the one value asked for: a text format instead of a switch
   between two fixed texts, a list instead of a second field. Give the parts of the same kind the same field.
2. Find the part that reads the value. When it has a config, add a field there (D23); a value only another part
   reads goes to that part's config. A reference to a child, the shape of one prefab or a value of one copy is not
   config: it is a field of the prefab's root script ([Prefabs](../Prefabs.md#where-a-value-is-set), K16).
3. A new config: a `ScriptableObject` named `<Purpose>Config` (D8) in the reader's `Runtime`, with
   `[CreateAssetMenu]`, each field serialized with a `Tooltip`, ids through their picker attribute (E1–E3).
4. Defaults in the core and the template stay generic; the value a game needs goes in the game's own asset (A2).
5. Create the asset with `asset.create` in the owner's `Configs`, its values with `asset.set` (B5). The part reads
   it through a serialized field of the asset that owns it (its installer, or a definition such as a level mode),
   set with `asset.set` and a `reference`, and through `GameConfigOverrides.Resolve` when a game may replace the
   whole config.
6. A game's value: its own asset of the same type in its feature set's **Configs**; never edit a package config
   (C12).
7. A value to change live: a Remote Config key with the config value as its default.
8. The tests from `find_tests.py`, then `check_source.py` (E1 warnings name id fields without a picker).

## Rules

A2, B5, C8, C12, D8, D23–D28, E1–E4, H1, H11, K16.

## Check before handing over

- Nothing new that is shown or felt has its value written in code.
- The value has one home: no copy of it in code or in a second config.
- The game's asset, not the core's or template's default, holds the game's value.
