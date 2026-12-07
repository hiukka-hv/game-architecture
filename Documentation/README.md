# Unity Architect Documentation

Start here when working on the project:

- [Architecture](Architecture.md): responsibilities, design rules and the
  observed composition flow.
- [Project Structure](ProjectStructure.md): source layout and locations.
- [Templates and branches](Templates.md): how game templates inherit from `main`.
- [Backlog](Backlog.md): open work and standing decisions.
- [Graphify](../graphify/README.md) explains how to build and query the repository-wide
  code index.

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
