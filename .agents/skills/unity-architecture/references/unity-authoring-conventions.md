# Unity Authoring Conventions

Read this reference before creating, moving, or renaming Unity project files,
folders, assets, types, assemblies, tests, Editor tools, or package content.
Use nearby verified conventions as evidence; do not invent a parallel taxonomy.

## Decision Order

Resolve authoring decisions in this order:

1. User-approved exact scope and exclusions.
2. Nearest `AGENTS.md` and relevant verified knowledge.
3. Architecture ownership and nearest `.asmdef` boundary.
4. Dominant convention in adjacent files of the same responsibility.
5. General C# or Unity convention only when the project has no local precedent.

If sources conflict, Codex records the conflict and chooses the closest
authoritative rule. Formatting tools cannot overrule architecture or user
intent.

## Exact Authoring Proposal

Before mutation, list every resource with:

- action: create, edit, move, rename, or delete;
- exact project-relative path;
- owning module, layer, namespace, and assembly when applicable;
- naming or placement evidence;
- paired Unity `.meta` operation when applicable;
- affected assembly and focused validation;
- explicit negative scope.

Do not approve a directory and later place unlisted files anywhere under it.
Each file operation remains exact.

## C# Files and Types

- Keep one primary top-level type per file unless adjacent code demonstrates a
  deliberate small-type grouping. Match the filename to the primary type.
- Match namespaces to the owning layer/module convention already used by the
  nearest assembly; do not derive a namespace mechanically from every folder.
- Use `PascalCase` for types and public members, `camelCase` for parameters and
  locals, and the repository's adjacent convention for private fields.
- Prefix interfaces with `I` when that matches the existing contracts.
- Use `Async` for task-returning methods when adjacent APIs follow that
  convention. Preserve cancellation, cleanup, and main-thread boundaries.
- Keep engine-independent contracts and policies outside Unity adapter code.
  Keep `MonoBehaviour`, `ScriptableObject`, Addressables, Editor APIs, and Unity
  object access inside the appropriate Unity layer.
- Keep installers and composition files thin; behavior belongs in focused
  services, steps, synchronizers, presenters, or adapters.
- Avoid public mutable state, magic hierarchy order, and new global ownership.
  Prefer narrow interfaces and immutable snapshots.

When editing an existing public/serialized API, preserve compatible defaults
unless correctness requires a documented break. Treat serialized renames and
asset migrations as explicit operations, not incidental refactors.

## Folder and Assembly Placement

- Place code under the module and responsibility that owns the behavior, not
  the feature that happened to request it.
- Respect `Core -> Systems -> Platforms.Unity -> GameFlow -> Game` dependency
  direction and the nearest `.asmdef` ownership.
- Put domain contracts/policies in the domain assembly, Unity adapters and
  hosts in the Unity runtime assembly, composition in `Game`, Editor code in an
  Editor-only assembly, and tests beside the owning module's test boundary.
- Do not create a new folder or assembly when an existing focused owner is
  adequate. Create one only when it represents a real boundary with repeated
  contents or dependency value.
- Before adding an assembly reference, verify both assemblies in the
  architecture profile and confirm the new edge follows layer direction.

## Unity Assets and Metadata

- Preserve an asset's `.meta` file when moving or renaming it so the GUID stays
  stable.
- Pair every created Unity asset or folder with a unique `.meta` file when the
  operation bypasses Unity's own authorized asset creation path.
- Never duplicate a `.meta` file or reuse a GUID.
- Prefer explicit references, catalogs, installers, and configuration assets
  over magic names, hierarchy order, Inspector order, or undocumented
  `Resources` lookup.
- Put provider credentials and platform-console steps outside committed assets;
  document and validate only the safe local configuration boundary.
- Keep generated or imported package output out of source-authoring locations
  unless the package workflow explicitly owns that artifact.

## Editor and Runtime Debug Surfaces

Before a non-trivial Editor workflow, read the project Editor authoring
standard. Add an Editor surface only when it improves repeated, cross-asset, or
error-prone authoring/diagnosis. Use the default Inspector for a few clear
fields.

Editor mutations must be discoverable, idempotent, Undo-aware, serialized
safely, cross-asset validated, and disabled in Play Mode when they could race
runtime state. Runtime Debug is for recurring device/app workflows, not
internal probes or one-off tests.

## Formatting

- Preserve line endings and encoding of edited files unless the repository has
  a configured formatter that intentionally changes them.
- Follow the formatting and ordering dominant in adjacent files. Avoid
  drive-by reformatting outside the approved change.
- Use a configured formatter or linter for mechanical checks when available;
  inspect its diff and preserve semantic scope.
- Keep comments focused on non-obvious intent, invariants, ownership, or
  failure boundaries. Do not narrate the code.
- Avoid unrelated renames and cleanup in a functional change. Propose them as a
  separate exact scope when they have independent value.

## Authoring Validation

After mutation, verify:

- every changed path appears in the approved exact list;
- no unrelated user change was overwritten;
- namespaces and assemblies own the new types;
- dependency direction and registrations remain valid;
- Unity asset/folder `.meta` pairs and GUIDs are correct;
- affected assemblies compile and focused tests pass when present;
- Editor, runtime, provider, and device claims are labelled according to the
  evidence actually obtained.
