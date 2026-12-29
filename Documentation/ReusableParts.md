# Reusable Parts

The parts every game shares (layout, controls, Shop and packs, rewards, tutorial) are listed in
[Capabilities](Capabilities.md), with their prefabs, configs and set-up README. Look there before writing a part: use
the one that exists, and extend it when it almost fits. The parts ship in the core package, so every game has them.
The art, prefab, texts, timings, packs and tracking placements stay in the game. How a prefab is made so that it can
be reused, and which way of reusing it fits (data, override, config, Variant, subclass), is in
[Prefabs](Prefabs.md#reusing-a-part) (K11–K15).

The level loop (win, lose, pause, HUD) belongs to the template of the game's genre; see [Templates](Templates.md).

## Adding a part

1. **G1** Search [Capabilities](Capabilities.md), then the module READMEs. When a part almost fits, add an optional field
   whose default keeps the present behavior instead of making a copy.
2. **G2** A new part starts in the game that needs it. It moves to the core when it holds no rule, text, art or id of that
   game and another game would use it unchanged. Say so and get approval first, because every game receives it.
3. **G3** When moving a script to the core, keep its `.meta` (GUID) and its serialized field names, so prefabs keep their
   links and values. Two scripts must never share a GUID in one project: delete the game's copy in the same commit
   that takes the new core version.
4. **G4** Leave route, placement and other id defaults empty; the game fills them in the Inspector.
5. **G5** Add a test, the set-up steps in the module's README and a block in [Capabilities](Capabilities.md).
