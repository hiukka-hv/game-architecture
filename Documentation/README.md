# Unity Architect Documentation

Start here when working on the project:

- [Architecture](Architecture.md): responsibilities, design rules and the
  observed composition flow.
- [Project Structure](ProjectStructure.md): source layout and locations.
- [Templates and branches](Templates.md): how game templates inherit from `main`.
- [Backlog](Backlog.md): open work and standing decisions.
- [Graphify](../graphify/README.md) explains how to build and query the repository-wide
  code index.

## Working on a part of the project

1. **Before editing**, read the relevant part of [Architecture](Architecture.md)
   to identify the owner and allowed dependencies. For example, GameFlow
   coordinates startup steps, while Core owns dependency injection and
   engine-independent lifecycle.
2. **Find the change points.** Use [Project Structure](ProjectStructure.md)
   and the relevant module README or design notes to locate the implementation.
   If a [Graphify](../graphify/README.md) index is available for the current
   branch, use it to look up symbols, callers and call chains. For startup,
   begin with UnityApplicationBootstrap or BootstrapApplicationComposer.
   When names repeat, select the source path for the active game, such as
   Assets/Game when working on the reference game. If the index is unavailable,
   trace the same entry points and callers through source search.
3. **Before wrapping up**, open the source identified during the analysis.
   If the change crosses a module boundary, check the relevant assembly
   definitions, installers, and scene or prefab wiring. After editing code,
   refresh the current branch's Graphify index if you use one. Update
   [Architecture](Architecture.md) when a responsibility, dependency rule,
   or flow documented there changes.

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
