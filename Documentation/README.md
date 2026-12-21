# Unity Architect Documentation

Start here when working on the project:

- [Architecture](Architecture.md): responsibilities, design rules and the
  observed composition flow.
- [Project Structure](ProjectStructure.md): source layout and locations.
- [Naming](Naming.md): folder, asset and identifier names for the whole repository.
- [Inspector Fields](InspectorFields.md): picker attributes for serialized ids, keys and routes.
- [UI Layout](UILayout.md): canvas, anchors and safe area when building a screen from a mockup.
- [Reusable Parts](ReusableParts.md): the shared UI, Shop, reward and tutorial parts to use before writing a new one.
- [Templates and branches](Templates.md): how game templates inherit from `main`.
- [Backlog](Backlog.md): open work and standing decisions.
- [Graphify](../Graphity/README.md) explains how to build and query the repository-wide
  code index.

## Working on a part of the project

1. **Identify the owner.** Read the relevant part of [Architecture](Architecture.md)
   to determine which layer or module owns the behavior and what it may depend on.
2. **Trace the current implementation.** Use [Project Structure](ProjectStructure.md)
   and the relevant module documentation to locate entry points and
   dependencies. If a [Graphify](../Graphity/README.md) index is available for
   the current branch, use it to find symbols, callers, and call chains.
   Otherwise, trace them through source search. Resolve duplicate names by
   checking the path and the context where the item is used.
3. **Inspect a comparable example before planning.** Check
   [Reusable Parts](ReusableParts.md) for a part to use or extend first. Open an existing
   implementation or asset with a similar role. Check how it is created,
   configured, and used, including authoring tools and shared components.
   For example, when adding an asset, inspect an asset of that kind and its
   references to determine what to reuse, what to override, and how the new
   asset will be registered or used. A serialized field that holds an id, key,
   route or address gets its picker attribute from
   [Inspector Fields](InspectorFields.md).
4. **Verify the change.** Confirm tool results and behavior in source and, where applicable, in
   assembly definitions, asset wiring, and tests. After editing code, refresh
   the current branch's Graphify index if you use one. Update
   [Architecture](Architecture.md) when a responsibility, dependency rule,
   or documented flow changes.

## Reading rules

The architecture is a target, not proof that every implementation conforms.
Current source and configuration establish what is implemented; a test file is
not evidence that the test passed. Record the actual host and result when
claiming a workflow is verified. Compilation does not establish performance,
provider behavior or visual correctness.

Documentation is being rebuilt. Module behavior, setup, public APIs, assets,
tests and distribution still need individual review. Existing module READMEs
under `Assets` are useful navigation, but check them against source before
relying on their claims. Keep each fact under one owner and update it when the
corresponding behavior or setup changes.
