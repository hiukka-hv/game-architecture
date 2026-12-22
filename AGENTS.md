# Working in this repository

- Follow the [project workflow](Documentation/README.md#working-on-a-part-of-the-project)
  when planning and verifying changes.
- Name every new or renamed folder, asset and identifier by
  [Naming](Documentation/Naming.md); read it before creating or importing assets.
- Give every serialized field that holds an id, key, route or address its picker
  attribute from [Inspector Fields](Documentation/InspectorFields.md).
- Before writing a UI, Shop, reward or tutorial part, look in [Reusable Parts](Documentation/ReusableParts.md) and use
  or extend what exists; list a new shared part there.
- Build every screen, popup or HUD from a mockup by [UI Layout](Documentation/UILayout.md):
  canvas reference, anchors, safe area, and renders at several screen sizes.
- When asked to use Graphify, read [the Graphify skill](Graphity/SKILL.md) and
  follow the [CLI instructions](Graphity/README.md).
- Run Edit Mode tests of a session with `Tools/UnityArchitect.Automation/unity_slots.py` under a session name of
  its own, so sessions test in parallel; see [Automation](Tools/UnityArchitect.Automation/README.md).
- Comments: explain contracts only on interfaces and abstract or base classes. Ordinary classes, their methods
  and fields get no comments; a one-line comment inside a method stays only where the code cannot say why
  (a frame wait, an ignored cancel). Remove other comments when a part is audited.
