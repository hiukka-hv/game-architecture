# Unity Scripts

How a component uses Unity's lifecycle, updates, objects and async calls. Each rule rests on the manual of the
installed Unity version; the pages are listed at the end. What a script may do for its feature is in
[Features](Features.md); how its prefab is split is in [Prefabs](Prefabs.md).

## Running every frame

- **L1** A script runs each frame only while it has something to do:

  | The need | Use |
  | --- | --- |
  | A component that is busy for a while (a banner, a fade, a flight) | `Update` with `enabled = true` when the work starts and `enabled = false` when it ends; saved disabled in the prefab |
  | A plain C# class | `IUnityLifecycle.Updated`, added when the work starts and removed when it ends ([Lifecycle](../Assets/UnityArchitect/Modules/Lifecycle/README.md)) |
  | A delay, or something every second | `IScheduler`, its handle disposed by the owner ([Scheduling](../Assets/UnityArchitect/Modules/Scheduling/README.md)) |
  | Hundreds of objects of one kind | one component that loops over all of them |
  | A value that changes at known moments | an event; no `Update` |

  Unity keeps the list of components to update and changes it when `enabled` changes, so switching it off is the way
  to stop the cost. `IUnityLifecycle` copies its list on each add and remove: subscribe per piece of work, not per
  frame. No component gets a box in the Inspector to choose whether it updates: a wrong box fails silently.
- **L2** `enabled` stops only what Unity calls each frame (`Update`, `LateUpdate`, `FixedUpdate`) and calls `OnDisable`.
  `Awake`, public methods and events still run. So it never stands for a state of the logic: `if (!enabled) return;`
  hides a missing state field.
- **L3** A method called each frame does not allocate or search: no LINQ, no string building, no `Find`, no
  `GetComponent`, no `Camera.main`; keep the result in a field. It writes a value only when the value changed.
- **L4** Motion follows elapsed time, never a count of frames, and sets its exact end value on the last step. Time that
  must stop with the game uses `Time.deltaTime`; a popup or a transition that shows while the game is paused uses
  `Time.unscaledDeltaTime`. A plain C# class reads the same two from `IGameClock`, and whoever pauses the game holds a
  handle of `IGameClock.AcquirePause` ([Time](../Assets/UnityArchitect/Modules/Time/README.md)); no code writes
  `Time.timeScale`.

## Showing and hiding

- **L5** Choose by what must stop:

  | To | Use | What stays |
  | --- | --- | --- |
  | Remove a whole part | `SetActive(false)` on its root | nothing under it runs, draws or takes taps; its coroutines stop for good |
  | Hide one picture or stop one hit area | `enabled = false` on the `Image`, the renderer or the collider | the rest of the part |
  | Fade a part | `CanvasGroup.alpha`, then `SetActive(false)` at the end | at alpha 0 its scripts run and it still takes taps |
  | Keep a part visible but not tappable | `CanvasGroup.interactable` and `blocksRaycasts` | drawing and scripts |

## Lifecycle

- **L6** Each method has one use:

  | Method | Use it for |
  | --- | --- |
  | `Awake` | the component's own references and start values; other objects may not be ready |
  | `OnEnable` / `OnDisable` | what holds only while the part is on: subscriptions, running work |
  | `Start` | what needs other objects to have run `Awake` |
  | `OnDestroy` | releasing what `Awake` or a binding took |

  `Awake` does not run on an inactive object until it is first activated, so a public method that may be called before
  that (`Show` on a hidden part) does not rely on it.
- **L7** Every subscription has its removal in the opposite method (`OnEnable` with `OnDisable`, `Bind` with
  `Unbind`), with the same method and not a lambda. Taking down twice is harmless.
- **L8** A static field or static event of game code is avoided; one that is needed is reset by a
  `RuntimeInitializeOnLoadMethod`, because it keeps its value when Play Mode starts without a domain reload.
- **L9** Data does not live in a `ScriptableObject` at run time: a config is read only. In the
  Editor a value written to it in Play Mode stays in memory and can be saved into the asset; in a build it is lost.

## Creating objects

- **L10** What appears and disappears during play comes from a pool (C21). Taking an object from a pool sets every
  value a former use may have changed: scale, color, alpha, sorting, parent, listeners.
- **L11** `Instantiate` and `Destroy` are for building and closing a level or a screen. `Destroy` acts at the end of the
  frame: code of the same frame still finds the object.

## Async

- **L12** `async void` is only for an event handler, and its whole body is in a `try` that logs. Everything else returns
  a task its caller waits for.
- **L13** After each `await` the object may be gone and the level may be another one: pass the token of the owner's
  lifetime, and check that the owner is still the same before touching anything.

## Sources

Unity Manual: *Event functions*, *Event function execution order*, *Using a custom update manager*, *Pooling and
reusing objects*, *Domain reloading*. Scripting API: `Behaviour.enabled`, `GameObject.SetActive`,
`MonoBehaviour.Awake`, `MonoBehaviour.OnEnable`, `MonoBehaviour.OnDisable`, `Object.Destroy`, `Camera.main`,
`SpriteRenderer.drawMode`. TextMesh Pro: *Text object, Auto Size*. The Editor installs them under
`Editor/Data/Documentation`; read the page of the installed version before changing a rule.
