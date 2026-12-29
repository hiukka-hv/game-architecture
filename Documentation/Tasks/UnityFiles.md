# Changing Unity files

## When

Any change to a scene, prefab, ScriptableObject asset, material, `ProjectSettings` file or `.meta` file, in any layer.

## What already exists

- Editor commands: `unity_automation.py --command` ([Automation](../../Tools/UnityArchitect.Automation/README.md#editor-commands)).
- Editor tools: **Create Popup...**, **Sync Addressables**, **Apply Default Font To Prefabs**, `new_template_feature.py`.
- `find_references.py`: who uses an asset. `find_tests.py`: which tests cover the code.
- `check_source.py` runs `unity_files.py`: a missing or orphaned `.meta`, a GUID used twice, a reference to a GUID
  nothing holds, a name or folder that breaks Naming, a sprite outside every atlas, an effect outside `Effects` and
  art out of proportion fail ([Validation](../../Tools/UnityArchitect.Validation/README.md)).

## Where

Assets keep their path and their `.meta`; folders and names follow [Naming](../Naming.md) (D1–D38).

## Steps

1. List the users of the file: `find_references.py --path <file> --also <template or game>` (A3).
2. Change it the first way that can (B5):
   1. an Editor command;
   2. an Editor tool from the list above;
   3. by hand in the Editor: give the user the exact steps (object, component, field, value);
   4. its YAML by hand, only for a value no command or tool sets yet: ask the user to save or close that file in
      the Editor first, change only the lines needed, and add the missing command to the Backlog.
3. Import and compile through the bridge (`unity_automation.py compile`); a command does it itself.
4. Check: the command's own check (`prefab.check`, `popup.check`), `find_references.py` again, the tests from
   `find_tests.py`, then `check_source.py`.
5. Commit each asset with its `.meta`; a rename is its own commit (D34). Move or rename an asset or a folder with
   `asset.move`, never by moving files on disk, so its GUID and every reference to it stay.

## Rules

A3, A4, B5–B7, C18, D33–D35.

## Check before handing over

- `check_source.py` passes, `unity-files` included.
- The users found in step 1 still open without missing references.
