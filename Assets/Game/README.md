# Game projects

Every project in this repository owns one folder here, and nothing outside it:

```
Assets/Game/
├─ Shell/        the application shell, on main: boot, splash, persistent services, loading, Menu
├─ <Template>/   a template branch's genre content, for example LevelBase
└─ <Game>/       a game repository's own content
```

Inside a project folder, files go scene, then function, then asset kind: `Loading/`, `Menu/`, `Gameplay/Level/`,
`Shared/` for what several scenes use. See [Naming](../../Documentation/Naming.md#folder-layout) for the layout and
[Templates and branches](../../Documentation/Templates.md) for what each project may change.

The shell is described in [Shell/README.md](Shell/README.md).
