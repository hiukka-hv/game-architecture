# Unity Authoring Conventions

This is the canonical authoring standard for project-owned Unity Architect
content. Read it before creating or editing code, or creating, moving, or
renaming files, folders, assets, assemblies, tests, Editor tools, or package
content.

## Rule Sources

The source label explains why a rule exists:

- **C# standard** - an established .NET/C# convention used unless a closer
  project constraint overrides it.
- **Unity requirement** - required to preserve Unity serialization, import,
  lifecycle, main-thread, or asset identity behavior.
- **Unity Architect decision** - the approved convention for this architecture
  family. It is not presented as a universal Unity rule.

User-approved scope and the nearest `AGENTS.md` override these defaults.
Architecture ownership overrides cosmetic similarity. Formatting tools never
authorize a rename, move, dependency change, or serialized migration.

## Adoption and Migration Policy

**Unity Architect decision**

- Apply the full standard to every new project-owned file and asset.
- Apply it to newly changed lines in existing files.
- Preserve compatible public APIs, serialized names, GUIDs, and unrelated
  formatting unless the approved Work Order contains an explicit migration.
- Do not mass-format, mass-rename, or reorganize legacy content as part of a
  feature change.
- Give a mechanical migration its own exact change list, compatibility plan,
  and validation.
- Treat third-party packages, imported SDKs, generated files, and vendor-owned
  content as external. Do not rewrite them to match this standard.

## Decision Order

Resolve an authoring decision in this order:

1. User-approved exact scope and exclusions.
2. Nearest `AGENTS.md` and verified project knowledge.
3. Architecture ownership and the nearest `.asmdef` boundary.
4. This canonical standard.
5. Dominant adjacent convention only where this standard deliberately leaves a
   choice open.

If evidence conflicts, Codex records the conflict and chooses the closest
authoritative rule. Do not invent a parallel taxonomy.

## Exact Authoring Proposal

Before mutation, list every resource with:

- action: create, edit, move, rename, or delete;
- exact project-relative path;
- owning module, layer, namespace, and assembly when applicable;
- naming and placement basis;
- paired Unity `.meta` operation when applicable;
- affected assembly and focused validation;
- explicit negative scope.

Approval of a directory does not authorize unlisted descendants. If the exact
list changes, recompute its approval fingerprint and request approval again.

## Architecture Placement

**Unity Architect decision**

Keep the dependency direction:

`Core -> Systems -> Platforms.Unity -> GameFlow -> Genres -> Game`

Place behavior with the layer that owns it:

| Layer | Owns | Must not own |
| --- | --- | --- |
| `Core` | Engine-independent contracts, primitives, policies | Unity APIs or game-specific composition |
| `Systems` | Reusable domain systems and policies | Unity hosts or title-specific content |
| `Platforms.Unity` | Unity adapters, hosts, Addressables, main-thread access | Game-specific composition |
| `GameFlow` | Ordered startup and transitions | Reusable system behavior |
| `Genres` | Optional reusable genre flow, defaults, and contracts | Game dependencies or title-specific policy |
| `Game` | Project composition, installers, presenters, content configuration | Reusable lower-layer policy |

Use the nearest owning `.asmdef`; do not create a folder or assembly when an
existing focused owner is sufficient. Add an assembly only when it creates a
real dependency, packaging, platform, or test boundary.

Keep Editor code in an Editor-only assembly. Keep tests at the owning module's
test boundary. Put provider/platform adapters behind stable lower-layer
contracts.

## Folder and File Names

**Unity Architect decision**

- Use `PascalCase` for project-owned technical folders.
- Use `PascalCase` for C# filenames and Unity technical asset names.
- Do not use spaces in project-owned technical paths.
- Do not use type prefixes such as `SO_`, `PF_`, `MAT_`, or `SCN_`.
- Use a descriptive responsibility suffix instead of an asset-type prefix.
- Avoid generic containers such as `Misc`, `Common`, `Managers`, or
  `Helpers` unless they represent a verified, narrow ownership boundary.
- A period-separated assembly name is an explicit exception, for example
  `UnityArchitect.Core.asmdef`.
- Generated and vendor paths retain the convention of their owner.

Use one primary top-level C# type per file. The filename must equal that type,
including the leading `I` for interfaces. A small private nested type remains
inside its owner. Multiple public top-level types require an explicit approved
exception.

Examples:

- `SaveCatalog.cs`
- `ISaveProvider.cs`
- `BootstrapGameFlowStep.cs`
- `SettingsPresenter.cs`
- `SaveServiceTests.cs`

## Namespaces

**Unity Architect decision**

Namespaces follow architecture ownership, not every physical folder segment.
Use these roots:

| Owner | Namespace pattern |
| --- | --- |
| Core | `UnityArchitect.Core.*` |
| Reusable system | `UnityArchitect.Systems.<Module>` |
| Unity platform adapter | `UnityArchitect.Platforms.Unity.<Module>` |
| Application flow | `UnityArchitect.GameFlow` |
| Genre package | `UnityArchitect.Genres.<Genre>.<Feature>` |
| Project composition | `Game.<Feature>` |

A folder move does not automatically authorize a namespace or API migration.
Verify assembly ownership and downstream consumers before changing either.

## C# Identifier Names

**C# standard with Unity Architect decisions**

| Symbol | Convention | Example |
| --- | --- | --- |
| Namespace, type, enum | `PascalCase` | `SaveSnapshot` |
| Interface | `I` + `PascalCase` | `ISaveProvider` |
| Method, property, event | `PascalCase` | `LoadAsync` |
| Parameter, local | `camelCase` | `saveSlot` |
| Private runtime field | `_camelCase` | `_saveProvider` |
| Private serialized field | `camelCase` | `defaultCatalog` |
| Constant or `static readonly` field | `PascalCase` | `DefaultCapacity` |
| Boolean | `is`, `has`, `can`, or `should` prefix | `isReady` |
| Collection | Plural noun | `registeredModules` |
| Task-returning method | `Async` suffix | `InitializeAsync` |
| Test fixture | `SubjectTests` | `SaveServiceTests` |

Name by responsibility and domain meaning. Avoid type noise such as
`saveServiceInstance`, Hungarian notation, and abbreviations that are not
established domain terms.

Treat acronyms as words: `Iap`, `Json`, `Url`, `Id`, and `Http`.
Preserve official product spellings such as `TMP` or `MAX`, and preserve
legacy public or serialized names until an approved migration exists.

Use these responsibility suffixes consistently when they describe the type:
`Config`, `Catalog`, `Defaults`, `Snapshot`, `Options`, `State`,
`Result`, `Provider`, `Module`, `Installer`, `GameFlowStep`,
`Condition`, `Scope`, `Presenter`, `View`, `Binder`, `Window`, and
`Tests`.

## Unity Asset Names

**Unity Architect decision**

Technical asset names use `PascalCase`, no spaces, and a responsibility
suffix. The extension already communicates the storage type, so do not add an
asset-type prefix.

| Asset responsibility | Pattern | Example |
| --- | --- | --- |
| Configuration | `<Feature>Config.asset` | `QualityConfig.asset` |
| Catalog | `<Feature>Catalog.asset` | `SceneCatalog.asset` |
| Defaults | `<Feature>Defaults.asset` | `AudioDefaults.asset` |
| Provider config | `<Provider>Config.asset` | `FirebaseConfig.asset` |
| GameFlow step | `<Action>GameFlowStep.asset` | `LoadProfileGameFlowStep.asset` |
| Scene | `<Purpose>.unity` | `Bootstrap.unity` |
| Prefab | `<Purpose>.prefab` | `SettingsView.prefab` |
| Material | `<Purpose>.mat` | `ScreenFade.mat` |
| Audio clip | `<Purpose>.<ext>` | `ButtonConfirm.wav` |

Artist-facing display labels may contain spaces when they are user content,
not technical identifiers. Keep the technical filename stable even when a
localized display name changes.

## Runtime Identifiers

**Unity Architect decision**

Runtime identifiers are data contracts, not filenames:

| Identifier | Convention | Example |
| --- | --- | --- |
| Addressable address | lowercase slash path | `ui/settings/panel` |
| Localization key | lowercase dotted path | `settings.audio.master_volume` |
| Physical Save module key | lowercase letters/digits with hyphens or underscores | `player-progress-chapter` |
| Logical domain identifier | Follow its owning contract; dotted IDs are not physical Save keys | `player.progress.chapter` |
| Analytics event | lowercase snake case | `level_started` |

Centralize identifiers when they are reused or migration-sensitive. Do not use
asset display names, hierarchy paths, or scene object order as hidden runtime
keys. Changing a persisted or externally observed identifier requires a
migration or compatibility plan.

## Configuration Values and References

**Unity Architect decision — approved 2026-10-11**

Apply this classification to new code and changed fields across Foundation,
modules, providers, Game, and Editor. Review legacy code in bounded slices;
this policy does not authorize a repository-wide migration.

| Value category | Required treatment |
| --- | --- |
| Game or operational policy | Configure content, timing, retry, capacity, environments and provider/platform choices at the owning boundary. Document units, defaults, limits and when changes take effect. |
| Technical constant or protocol identifier | Keep one authoritative owner. Explain non-obvious constraints; preserve persisted and external identifiers. Do not expose an invariant as a user setting. |
| Reference to existing catalog/config data | Select from the owning source, retaining its stable ID as storage when required. Do not require users to retype a known identity. |
| Reference to a Unity asset | Prefer a typed serialized asset reference when its lifecycle and packaging support it; retain intentional address/key contracts where direct references are inappropriate. |
| Identity of new authored content | Provide explicit creation or validated entry. Check uniqueness and format; distinguish creating an identity from selecting a reference to it. |
| External identity with no discoverable catalog | Allow validated manual entry with documented source and format. Do not invent options or require remote discovery for ordinary Inspector drawing. |

Choose useful backward-compatible defaults where safe. Do not move every literal
into configuration, invent extension APIs without a consumer, or allow secrets
in config assets. A field named "Id" alone is not proof that a picker is possible.

Provider/platform choices and their capabilities come from their owning contracts
and composition. Adding a supported implementation must not require updating
parallel hard-coded lists in runtime, Inspector and validation. Verify the actual
extension path with a consumer when claiming that replacement is supported.

A review finding records the exact file/field, category, current failure risk,
authoritative source, proposed configuration or selector, compatibility impact,
and acceptance observation. Prioritize data integrity, wrong account/environment,
startup and provider failures before authoring convenience. Verify defaults,
invalid input, relevant cancellation/lifecycle paths and config/documentation
agreement in proportion to the change; a search hit is a candidate, not a defect.

## Formatting

**C# standard with Unity Architect decisions**

- UTF-8 without BOM.
- Four spaces; never tabs for indentation.
- Allman braces and braces for every control-flow body.
- One final newline and no trailing whitespace.
- Target 100 columns; treat 120 as the normal maximum.
- Prefer explicit types. Use `var` only when the type cannot be written, such
  as an anonymous type.
- Put `System` using directives first and keep one ordered using block.
- Keep attributes on their own line.
- Wrap long invocations and declarations one argument or parameter per line
  when that makes ownership and diff review clearer.
- Preserve the existing line ending of a legacy file. New non-generated text
  files use LF. Do not normalize an entire file incidentally.

Use this member order unless a narrow local pattern improves the type's main
workflow:

1. constants and static readonly fields;
2. serialized fields;
3. private runtime fields;
4. constructors and Unity messages;
5. public properties and events;
6. public methods;
7. protected methods;
8. private methods;
9. nested private types.

The repository `.editorconfig` encodes only rules that editors and Roslyn can
apply safely. It intentionally does not enforce the serialized-field exception
or architecture placement mechanically.

## Code Construction Rules

**C# standard with Unity Architect decisions**

- Make concrete classes `sealed` by default when inheritance is not an
  intentional extension point.
- Add an interface only at a real ownership, test, provider, platform, or
  replaceability boundary.
- Prefer constructor injection for plain C# services. Composition code supplies
  dependencies; services do not perform global lookup.
- Keep installers thin. Put behavior in focused services, steps,
  synchronizers, presenters, or adapters.
- Validate complete input before mutating observable state.
- Use result or status objects for expected operational failures. Reserve
  exceptions for invalid programming state or genuinely exceptional failure.
- Avoid public mutable fields and broad mutable service locators.
- Prefer narrow interfaces and immutable snapshots.
- Avoid unnecessary work when a value did not change.
- Comments explain non-obvious intent, invariants, ownership, or failure
  boundaries; they do not narrate the code.

## Async, Lifecycle, and Ownership

**Unity requirement with Unity Architect decisions**

- Put `CancellationToken` last.
- Do not block with `.Wait()`, `.Result`, or synchronous waits on Unity's
  main thread.
- Do not use `async void` except for a Unity/event bridge that catches and
  reports every failure.
- Keep Unity object access on the main thread.
- Make initialization, repeated initialization, cancellation, shutdown, and
  disposal deterministic.
- Record which component owns each resource and release it exactly once.
- Release Addressable handles exactly once.
- Clean up partial work when cancellation or failure occurs after ownership has
  changed.
- Keep steady-state hot paths allocation-free where practical. Avoid LINQ,
  reflection, and hidden allocations in frame-sensitive code.
- Measure visible runtime work against a target-device frame budget before
  claiming it is smooth or optimized.

## Unity Serialization and Metadata

**Unity requirement**

- Use `[SerializeField] private` fields; do not expose public fields merely for
  the Inspector.
- Preserve serialized field names. Use Unity's supported rename migration when
  a rename is explicitly approved, then validate existing assets and scenes.
- Preserve an asset's `.meta` file when moving or renaming it so its GUID
  remains stable.
- Pair every Unity asset and folder created outside an authorized Unity asset
  workflow with its `.meta` file.
- Never duplicate a `.meta` file or reuse a GUID.
- Keep provider credentials and platform secrets out of committed assets.
- Prefer explicit references, catalogs, installers, and configuration assets
  over magic names, `Resources` lookup, hierarchy order, or Inspector order.

## Editor and Runtime Debug

**Unity Architect decision**

Before a non-trivial Editor workflow, read the project Editor authoring
standard. Add an Editor surface only for a repeated, cross-asset, diagnostic,
or error-prone authoring workflow. Use the default Inspector for a few clear
fields.

Editor mutations must be discoverable, idempotent, Undo-aware, serialized
safely, cross-asset validated, and disabled in Play Mode when they could race
runtime state. Runtime Debug is for recurring device/app workflows, not
internal probes or one-off tests.

## Tests

**C# standard with Unity Architect decisions**

- Name the fixture `SubjectTests`.
- Name tests `Member_WhenCondition_ExpectedOutcome`.
- Keep Edit Mode tests engine-independent where possible.
- Use Play Mode only for behavior that needs Unity lifecycle, scene, rendering,
  input, timing, or platform evidence.
- Test observable contracts and lifecycle boundaries, not private
  implementation details.
- Add regression coverage for a diagnosed non-obvious failure when the test is
  stable and proportionate.

## Review Levels

Use these levels consistently:

- **Error** - violates an approved invariant, breaks compilation or
  serialization, creates a missing/duplicate identity, or leaves unsafe partial
  state. Must be fixed before completion.
- **Warning** - material maintainability, compatibility, ownership, or
  validation risk. Resolve or explicitly defer with a reason.
- **Recommendation** - an improvement with no current correctness failure.

## Bounded Authoring Validation

After mutation, run:

```powershell
python .agents/skills/unity-architecture/scripts/validate_authoring.py `
  --paths <changed-path> [<changed-path> ...] `
  --new-paths <created-path> [<created-path> ...]
```

Omit `--new-paths` when nothing was created. The validator:

- accepts explicit paths only;
- rejects missing paths and paths outside the repository;
- never scans descendants of a supplied directory;
- checks project-owned technical path names;
- checks C# filename/primary-type alignment conservatively;
- checks UTF-8, indentation hygiene, final newline, and stricter LF rules for
  new text files;
- checks the exact Unity asset/folder `.meta` pairs it can observe;
- reports deterministic JSON and never writes.

The validator does not prove semantic placement, public API compatibility,
serialized migration safety, global GUID uniqueness, assembly compilation, or
Unity import state. Codex must review those boundaries and run the
proportionate compiler, test, manifest, Unity MCP, or device evidence.

Before handoff, also verify:

- every changed path appears in the approved exact list;
- unrelated user changes remain intact;
- namespaces and assemblies own the changed types;
- dependency direction and registrations remain valid;
- affected assemblies compile when code or assembly definitions changed;
- Editor, runtime, provider, performance, and device claims match the evidence
  actually obtained.
