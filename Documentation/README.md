# Unity Architect Documentation

Start here when working on the project:

- [Workflow](Workflow.md): the steps for every request.
- [Capabilities](Capabilities.md): what the core and the template already give.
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

Follow [Workflow](Workflow.md) for every request. Check [Capabilities](Capabilities.md) before building, and
keep module READMEs in the shape of the [Module README template](ModuleReadme.md).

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
