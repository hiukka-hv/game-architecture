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
- [Features](Features.md): how a feature is split into parts that are added, removed or changed alone.
- [Prefabs](Prefabs.md): splitting a prefab into parts, reusing them, and where each value is set.
- [Unity Scripts](UnityScripts.md): updates, lifecycle, showing and hiding, pools and async in components.
- [Reusable Parts](ReusableParts.md): the rules for adding a shared part or moving one to the core.
- [Templates and branches](Templates.md): how game templates inherit from `main`.
- [Backlog](Backlog.md): open work and standing decisions.

## Working on a part of the project

Follow [Workflow](Workflow.md) for every request. Check [Capabilities](Capabilities.md) before building, and
keep module READMEs in the shape of the [Module README template](ModuleReadme.md).

## Reading rules

The architecture is a target, not proof that every implementation conforms.
Current source and configuration establish what is implemented; a test file is
not evidence that the test passed. Record the actual host and result when
claiming a workflow is verified. Compilation does not establish performance,
provider behavior or visual correctness.

Module READMEs are being brought to the [Module README template](ModuleReadme.md). A README in that shape says
which commit it was checked against; read the code changed since then. Any other README is navigation: check it
against the source before relying on it. Keep each fact under one owner and update it in the task that changes it.
