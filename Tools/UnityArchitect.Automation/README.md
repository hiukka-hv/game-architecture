# Unity Architect Automation

This bridge asks the Unity Editor already owning the project to import current
filesystem changes, report compiler diagnostics, and run focused Edit Mode
tests without Unity MCP or visible UI control.

The Editor must be open. The Editor runs one request at a time; a second client
waits in line (`queue/` tickets, first come first served) instead of failing.
`--queue-timeout` bounds the wait (default 600 s) and `--no-queue` restores the
immediate `busy` answer. Every result is accepted only when its token and
canonical source hash match the request.

## Who uses an asset: `find_references.py`

```sh
python -B Tools/UnityArchitect.Automation/find_references.py --path Assets/Game/Shell/Persistent/Prefabs/Rewards/RewardFlyIcon.prefab --also ../level-base
```

It reads the GUID from the `.meta` of each `--path` (an asset, a prefab or a script) and lists, per project, every
prefab, scene, asset and other Unity file under `Assets` and `ProjectSettings` whose text holds that GUID, as
`file:line`. A path without a `.meta` is listed under `noMeta`. `--also` adds a template or a game; files it shares
with this repository (the same path, such as a copied Shell) are left out. Unity files saved in binary mode and
references made through a string (an Addressables address, a `Resources.Load` path) are not found: search those by
hand.

## Which tests to run: `find_tests.py`

```sh
python -B Tools/UnityArchitect.Automation/find_tests.py --since HEAD --also ../level-base --also ../<game>
python -B Tools/UnityArchitect.Automation/find_tests.py --path Assets/Game/Shell/Persistent/Runtime/Rewards/Wallet.cs
```

It reads the changed C# files (`--path`, or `--since <ref>` for the git diff plus untracked files), takes the types
they declare at namespace level, and lists, per project, the test fixtures that name a changed type (`direct`), that
name a type of a file using it (`user`), or that changed themselves (`changed`), with each fixture's assembly. Pass
the assemblies as `--assembly` and the fixtures as `--test-name` to `unity_slots.py` or `unity_automation.py`.

`--also` adds a template or a game that uses this code; files it shares with this repository (the same path, such
as a copied Shell) are left out, so only its own code counts. It matches names as words in the text, so it can list
a fixture more than needed, never one that names a changed type. It does not trace prefabs, scenes or assets (they
are listed under `notTraced`) or code that reaches the type through reflection or a string: add those tests by hand.

## Which runner to use

| Need | Use |
| --- | --- |
| Quick check while you work in the open Editor | `unity_automation.py` (shared Editor, queued) |
| Agent sessions or long runs that must not wait for each other | `unity_slots.py` (own slot per session) |
| Play Mode | The open Editor's Test Runner |

## Parallel sessions: `unity_slots.py`

Unity locks a project folder to one process, so sessions cannot test in parallel inside one project. A slot is a
separate project folder with its own `Library` (copied from the main project once) whose `Assets`, `Packages`,
`ProjectSettings` and the local package folders the manifest names (`file:../X`) are junctions to the session's git
worktree. Each run starts batch-mode Unity in the slot, so a broken compile in one session never stops another.

```powershell
python Tools/UnityArchitect.Automation/unity_slots.py test --session shop-fix `
  --assembly UnityArchitect.Affected.Tests --test-name Namespace.FixtureTests
python Tools/UnityArchitect.Automation/unity_slots.py list
python Tools/UnityArchitect.Automation/unity_slots.py release --session shop-fix --remove-worktree
```

- The session's code lives in `<repo>-sessions/<session>` (created from `HEAD` when missing; pass `--worktree` for
  another folder, also the main project). Edit and test there; uncommitted changes are tested as they are.
- A session keeps its slot, so later runs only recompile what it changed. Up to `--max-slots` (3) slots; when all
  run, a session waits in line (`--queue-timeout`, 1800 s) and then takes the least recently used free slot.
- Slots live in `~/.unityarchitect-slots/<project>`, not `%LOCALAPPDATA%` (Microsoft Store Python redirects writes
  there). Results and logs are in its `results/`. Set `UNITY_EXE` when the Editor is not under Unity Hub.
- Exit codes: 0 passed, 1 failed or rejected, 2 input or environment error, 3 still queued.
- Batch mode writes Editor-generated changes (`.meta`, provider settings) into the session worktree like the Editor
  does; leave them out of commits.

Measured on game-architecture (Library 3 GB, one fixture): a new slot copies Library in about 30 s and its first run
takes about 4 minutes (full compile at a new path); a rerun with unchanged code takes about 60 s; switching a slot to
different code takes 100-140 s. Two sessions ran side by side in the same time as one.

## Compile

```powershell
python Tools/UnityArchitect.Automation/unity_automation.py compile `
  --path Assets/UnityArchitect/Path/ChangedFile.cs `
  --assembly UnityArchitect.Affected.Assembly
```

## Editor commands

An agent does Editor work (creating a popup, building a prefab, creating or setting an asset, registering
Addressables, rendering and checking a prefab, running the game) through named commands, never by editing prefab or settings YAML. The
open Editor runs a command after the request's source compiled; each command checks the rules it owns before writing
and reports what it checked by rule code.

Commands, and compiles and tests sent to `unity_automation.py`, need the project open in the Editor. Before sending
one, check it: a Unity window titled with the project's folder name is open (`Temp/UnityLockfile` also exists while
it is open, but can stay after a crash). When it is not open, stop and ask the user to open it; a request sent to a
closed Editor waits until `--wait-seconds` and proves nothing.

```powershell
python Tools/UnityArchitect.Automation/unity_automation.py command --command prefab.render `
  --arguments '{"prefab": "Assets/Game/Shell/Menu/Settings/Prefabs/SettingsPopup.prefab", "activate": ["View"]}' `
  --path Assets/Game/Shell/Menu/Settings/Prefabs/SettingsPopup.prefab `
  --assembly UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
```

`--arguments` takes a JSON object or the path of a JSON file. `--path` binds the files the command depends on (the
scripts just written, the prefab); `--assembly` names the assembly that holds the command. The result carries
`commandName` and `commandOutput`; a failed rule fails the request.

| Command | Arguments | Does | Rules |
| --- | --- | --- | --- |
| `popup.create` | `name`, `functionFolder`, `catalog`, `group`, `mode` (`Mvp`, `NavigationOnly`, `CustomTarget`), `viewType`, `binderType`, `popupType`, `route`, `loadPolicy`, `preload` | Creates `<functionFolder>/Prefabs/<name>.prefab` with the shared transition, registers it in the catalog with the address `<name>`; rejects a folder outside a project's function folder before writing. Scripts are written and compiled first. | D1, D10, D13, D16, F39 |
| `popup.check` | `prefab` | Checks the popup standard and that the address is the file name. | D10, F39 |
| `prefab.check` | `prefab` | Lists every element that breaks a measurable layout rule, with its path. | D29, F16, F25, F34, F38 |
| `prefab.render` | `prefab`, `activate` (children to show, `View` for a popup), `deactivate` (children to hide), `sizes` (`label`, `width`, `height`, `safeTop`, `safeBottom`, `safeLeft`, `safeRight`), `mockup`, `keepSize`, `referenceWidth`, `referenceHeight` | Renders the prefab at the F40 sizes (mockup, tall phone with a notch, tablet) into `Library/UnityArchitect/Automation/Renders/<Prefab>/`; with a mockup of the same size also an overlay. Open the PNGs and compare. | F40 |
| `prefab.apply` | `prefab`, `create` with `ui` (a new prefab, RectTransform root) or `variantOf` (a new Variant of that prefab), `createFolders`, `operations` | Runs the operations on the prefab in memory and saves it only when each one succeeded. Then checks it like `prefab.check` and fails only on a finding the operations added; findings that were there before are listed as `remainingFindings`. | D1, D13, D29, F16, F25, F34, F38 |
| `asset.create` | `type` (full name of a ScriptableObject), `path`, `createFolders`, `values` | Creates the asset with its values; refuses a path that exists, a missing folder unless `createFolders`, or a type that cannot be saved. | D1, D13 |
| `asset.set` | `asset`, `values` | Writes the values into an asset under `Assets` and lists each field before and after; one wrong value writes nothing. Refuses prefabs, scenes and package assets. | C12 |
| `asset.move` | `moves` (`from`, `to`), `createFolders`, `removeEmptyFolders` | Moves or renames assets and folders through the AssetDatabase, so GUIDs and references stay; checks every move first (under `Assets/`, same extension, free target, folder per D13) and moves nothing when one fails; can delete the folders it emptied. | B5, D13, D34 |
| `font.apply` | `profile`, `prefabs` (limit to these), `apply` | Lists the texts in the project's prefabs that do not use the profile's default font; with `apply` it gives them that font. | F28 |
| `addressables.register` | `manifest`, `entries` (`asset`, `group`) | Adds the assets to the owner's manifest and syncs. Refuses a group that holds entries no manifest lists, because Sync would remove them. | D10 |
| `game.create` | `game`, `example` (an example's name, or none), `status` (only report) | Makes a new game like *Game Setup > Create Game*. It finishes after the copied scripts compiled: run it again with `status` for the report. | C7, D13 |
| `addressables.sync` | `apply` | Reports how Addressables differ from the manifests; with `apply` it syncs. | D10 |

A value in `values` is `{"property": "<SerializedProperty path>", "value": "<text>"}`, or `"reference": "<path>"`
for a reference field, with `"append": true` to add it as a new element of a list. Text is read by the field's
type: numbers with a dot, `true`/`false`, an enum name, a color `#RRGGBBAA`, a vector or rect as `x,y[,z,w]`.
A reference is an asset path, or in `prefab.apply` the path of an object in the prefab (`.` is the root). Field
paths are the serialized names (`m_RaycastTarget`, `items.Array.data[0]`); read them in the asset's YAML or the
Inspector's debug mode.

`prefab.apply` operations, each `{"op": ..., "path": "<object in the prefab, . or empty for the root>"}`; a path
may start with the root's name, as the findings of `prefab.check` give it:

| `op` | Fields | Does |
| --- | --- | --- |
| `add` | `name`, `index` | Adds an empty child of `path` (a RectTransform under UI). |
| `instance` | `source`, `name`, `index` | Nests an instance of the prefab `source` under `path`. |
| `remove`, `rename` | `name` for rename | Removes or renames the object; refused inside a nested prefab or on the root. |
| `move` | `parent`, `index` | Moves the object under `parent` or to `index` among its siblings. |
| `rect` | `anchorMin`, `anchorMax`, `pivot`, `anchoredPosition`, `sizeDelta` | Sets the given parts of its RectTransform. |
| `component` | `component` | Adds the component (`Image` or a full name). |
| `set` | `component` (`GameObject` for the object itself), `values` | Writes the values into that component. |

A prefab Unity saved has no Undo; git is the way back, so read the diff of every prefab a command changed.

### Running the game: `play.run`

`play.run` enters Play Mode in the open Editor from `startScene` (default: the first enabled scene in Build
Settings), runs the steps in the game's player loop, leaves Play Mode and restores the Editor's start scene. The
Editor is busy for the whole run; keep its Game view open, since screenshots are taken from it at its size.

```json
{"startScene": "Assets/Game/Shell/Bootstrap/Scenes/Bootstrap.unity", "allowErrors": false, "steps": [
  {"action": "waitFor", "target": "MenuScreen", "seconds": 60},
  {"action": "click", "target": "SettingsButton"},
  {"action": "waitFor", "target": "Header/CloseButton", "seconds": 10},
  {"action": "screenshot", "name": "Settings"},
  {"action": "measure", "seconds": 5, "name": "Settings"}
]}
```

| `action` | Fields | Does |
| --- | --- | --- |
| `waitFor` | `target`, `seconds` (default 30) | Waits until exactly one active object's path ends with `target`. |
| `wait` | `seconds` | Waits that long in real time. |
| `click` | `target`, `seconds` | Waits for the object, then taps its center through the EventSystem; fails when another object covers it. |
| `screenshot` | `name` | Saves the Game view to `Library/UnityArchitect/Automation/Play/<name>.png`. |
| `measure` | `seconds`, `name` | Samples every frame through `ProfilerRecorder`: frame time (average, p95, max), main thread, GC per frame, draw calls, batches, SetPass, used memory; -1 when Unity gives no counter. |

The output lists each step's outcome, the screenshots, the measurements, the Game view size, every error or
exception logged during the run and the number of warnings. Editor numbers include the Editor's own work: compare a
change by running the same script before and after it on the same machine, and take absolute numbers from a device.
A step that fails stops the run; a logged error fails it unless `allowErrors`.
Give `--wait-seconds` enough for startup; the steps stop about 20 seconds before it so Play Mode can end. Batch
slots cannot run it: there is no Game view.

A new command is a top-level class implementing `IUnityAutomationCommand` in the Editor assembly of the module that
owns the work, with a test; add it to this table.

## Focused Edit Mode tests

```powershell
python Tools/UnityArchitect.Automation/unity_automation.py test `
  --path Assets/UnityArchitect/Path/ChangedFile.cs `
  --path Assets/UnityArchitect/Path/ChangedTests.cs `
  --assembly UnityArchitect.Affected.Tests
```

Repeat `--path`, `--assembly`, or `--test-name` as needed. A test request
always imports and verifies source before Test Runner execution. Compiler
errors, stale source, missing assemblies, zero discovered tests, failed tests,
and timeout fail closed.

The default `unity-test-runner` backend retains Unity's complete Edit Mode
lifecycle. When a verified fixture group uses only plain NUnit contracts, an
explicit backend can bypass Unity Test Runner package-wide prebuild hooks:

```powershell
python Tools/UnityArchitect.Automation/unity_automation.py test `
  --runner nunit-contract `
  --path Assets/UnityArchitect/Path/ChangedFile.cs `
  --assembly UnityArchitect.Affected.Tests `
  --test-name Namespace.ExactFixtureTests
```

`nunit-contract` is fail-closed and never an automatic fallback. It requires
one or more exact fixture names and exactly one declaration directly on each
fixture (not inherited, assembly-wide, or method-only):

```csharp
[Property("UnityArchitect.NUnitContract", "ContextFree")]
public sealed class ExampleContractTests
{
    // Reviewed tests, setup, teardown and called code do not require
    // Unity SynchronizationContext, PlayerLoop or Test Runner lifecycle.
}
```

This is a reviewed compatibility promise, not automatic call-graph analysis.
Do not bulk-annotate fixtures merely because they use `[Test]` or return `Task`.
Unknown compatibility uses `unity-test-runner`; existing unannotated fixtures
remain runnable there. A declaration cannot override the existing exclusions.
The direct backend rejects wildcards, Unity test attributes,
Unity test lifecycle interfaces, coroutine tests, missing assemblies, partial
or zero discovery, skipped or inconclusive tests, stale source, timeout, and
missing NUnit XML. Use the default backend for `[UnityTest]`, Play Mode,
`IEnumerator`, `UnitySetUp`/`UnityTearDown`, prebuild/post-build setup, and any
other Unity Test Runner extension.

The direct backend executes selected NUnit work on Unity's main thread and
temporarily detaches the synchronization context so pending `Task`
continuations cannot deadlock the Editor. It also rejects apartment,
parallelizable, and dedicated-thread semantics. A test may use Unity objects
only in its synchronous main-thread portions; Unity object access after an
asynchronously incomplete await requires the default Unity Test Runner path.
Code using context-dependent Task-to-UniTask conversion also requires that
path, even when its test method has only `[Test]`. A backend rejection is not
a product assertion failure and must not trigger changes to runtime threading.

Before Test Runner execution, the Editor waits until compilation is complete
and both Unity artifact versions remain unchanged for the bounded asset
database quiet period. A compilation or domain reload returns the request to
that same gate. Existing request-bound paths under `Assets` and embedded
package content are explicitly queued with `ForceUpdate`; `.meta` files and
root package configuration are handled by the following project refresh rather
than passed to `ImportAsset`. The active request state is persisted before any
Asset Database call. Import, compilation, and domain reload then proceed under
Unity's normal asynchronous lifecycle instead of forcing a reload from inside
the bridge update callback. The artifact-version quiet gate still prevents
Test Runner from starting while Asset Import Workers publish source artifacts.

The client prints a compact terminal summary by default. It preserves the
freshness identity, compiler and test counts, requested-assembly verification,
failures, and NUnit XML path without repeating the complete Unity assembly
catalog. Add `--full-result` only when the raw result is needed for diagnosis.

Batch all approved filesystem changes and deterministic local checks before
one bridge invocation. Pass every changed source path and required assembly in
that request instead of refreshing or running global validation after each
file.

Transient request, active-state, JSON result, and NUnit XML files live under
`Library/UnityArchitect/Automation` and are not package or source artifacts.

This first version intentionally supports Edit Mode only. Play Mode, device,
visual, performance, and concurrent manual Test Runner validation remain
separate evidence boundaries.
