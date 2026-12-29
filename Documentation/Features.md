# Features

How a feature is split into small parts, so that adding, removing or changing one part touches only that part's
files. It binds the core, every template and every game. Existing code that is not split this way is not a model; it
is split when it is reworked.

## Goal

- **Add** a part or a variant (a reward kind, a startup step, a popup, a mode): add its files and one registration.
- **Remove** it: delete its files and that registration.
- **Change** it: edit its own files.

No other file changes in any of the three. When one would, the split is wrong.

## Parts of a feature

| Part | Holds | Never |
| --- | --- | --- |
| Config | Values, as a ScriptableObject | Logic |
| Data | State and its saved form | Behavior of other parts |
| Logic | Rules on the data: one class per job | Views, Unity UI, popups |
| Variant | One kind behind the feature's contract: a class of its own when it behaves differently, an asset of a shared class when only its values differ (H10) | Code of other variants |
| Coordinator | Calls the parts in order and raises the feature's events | Work of a part |
| Presentation | Prefab, View and Presenter | Rules or saved state |
| Observer | Listens to events: analytics, tracking, sound, haptics | Being called by the logic |
| Contract | The interface or event other features use | Exposing classes inside the feature |
| Installer | Registers the parts (`GameFeatureInstaller`, a `GameFeatureSet` entry) | Logic |
| Tests | One test class per part | Testing several parts through one |

## Rules

1. **H1** One class does one job of the table above. A file named after a job (`Mode.Payment.cs`) is a separate job: make
   it its own class. A config holds only the values of the part that reads them ([Naming](Naming.md#configs), D23).
2. **H2** Every variant stands behind one contract the feature calls, with an asset of its own; one that behaves
   differently is a class of its own (H10). The feature never special-cases a variant by type (`is X`, a `switch` on a
   kind): what differs lives in the variant.
3. **H3** The coordinator stays thin: it starts, orders and ends the parts. A flow that belongs to another feature (an offer
   popup inside an item file, a purchase inside a level flow) moves to that feature.
4. **H4** Features talk through a contract the owner exposes or a C# event on it, never by reaching into another
   feature's classes. Inside `Assets/Game` a feature may also use an event channel asset (the
   [Events](../Assets/UnityArchitect/Modules/Events/README.md) module) that a designer wires in the Inspector; a core
   module never requires one ([Architecture](Architecture.md), I8).
5. **H5** Each method belongs to the feature and the job its folder and file name say.
6. **H6** A feature registers itself: its installer and its `GameFeatureSet` entry. Removing the feature is deleting its
   folder and that entry.
7. **H7** Review the split when a class (all its partial files together) passes about 500 lines (B1), holds more than
   about 7 services, or has partial files named after jobs.
8. **H8** A part attaches itself to the moments its owner offers (prepare, begin, end, release) and frees itself there.
   The coordinator runs a list of parts; it has no field, flag or call for one part by name. A part of a prefab
   attaches through its place in the prefab (K2), a part of a feature through its installer (H6). An owner that
   offers no moment for the part gets one first.
9. **H9** Pick how two parts connect by what the caller needs:

   | The caller needs | Use |
   | --- | --- |
   | Nothing back: something happened, whoever cares reacts | An event (H4) |
   | Its turn: parts that must wait for each other | A list of steps whose order is data, each step ending by itself |
   | An answer or a result | A call through the owner's contract |

   Rules that decide a win, a loss, a payment or saved data are calls, never a chain of events.
10. **H10** Kinds that share a flow share one base class that owns that flow; a kind overrides only what differs.
    Inherit one level deep. Kinds that differ only in values or pictures are one class with several assets. Small
    behaviors that combine freely are separate components, not a deeper hierarchy.
11. **H11** What someone may want different tomorrow is a field with a `Tooltip` in the part's config: times, sizes,
    colors, curves, sounds, text formats, order, on and off
    ([Adding a config or a tuning value](Tasks/Config.md)). The field covers the kind of change, not only the value
    asked for. A number the rules or an algorithm rest on stays a named constant.

## SOLID here

| Principle | Rule | Sign that it is broken |
| --- | --- | --- |
| Single responsibility | H1, H3, H5 | The class name needs "and"; two reasons to edit one file |
| Open for extension, closed for change | H2, H6, H8 | A new kind or part edits a `switch`, a list of flags or the coordinator |
| Substitution | H10 | An override that throws, does nothing where the base promises work, or is checked by type |
| Interface segregation | B2, H4 | A user implements or receives members it never uses |
| Dependency inversion | B2, H4, H9 | Logic names a view, a popup or another feature's class |

An interface needs a real boundary (B2); SOLID is not a reason to add one.

## Folders

Where a function sits and which file goes where is [Naming](Naming.md#folder-layout) D13. A function splits its
files by kind; its variants never get a folder of their own and sit next to each other in those kind folders:

```text
<Scene>/<Function>/                 Gameplay/Boosters/
├── Runtime/                        the contract, the coordinator, the installer, HammerBooster.cs, BombBooster.cs
│   └── <Job>/                      a shared job with several files (Presentation, Tracking, Remote, ...)
├── Configs/                        BoosterConfig.asset, HammerBooster.asset, BombBooster.asset
├── Prefabs/                        the function's prefabs and its variants' prefabs
├── Art/                            IconHammer.png, IconBomb.png
├── Effects/                        BombBlast.prefab with its material and textures (D38)
├── Audio/                          SfxHammerHit.wav, SfxBombBlast.wav
└── Events/                         event channel assets the function raises
```

- Adding a variant adds its files to the kind folders and one registration; removing one deletes those files,
  found by the variant's name (D37), and its entry.
- A thing of the game with its own behavior and assets (a player, an enemy set, an offer) is a function with its
  own folder, not a variant (D13).
- A kind folder exists only when the function has files of that kind (D17).
- An asset that a second function or scene starts to use moves up to the smallest owner holding all its users (D13).
- Pack the function folder in the scene's Sprite Atlas, so a new variant's sprites are packed too (D36).
- Editor code and tests stay in the project's `Editor/<Function>` and `Tests/Editor/<Function>` (D18).
- Core modules differ: a provider wraps an SDK and keeps a folder of its own (`Modules/Advertising/Providers/AdMob`,
  D12).
- The shell's Loading and Splash show the shared parts: `Runtime/Flow` holds the execution contracts and services,
  `Runtime/Presentation` the presenters, binders and views; the config and module stay at the `Runtime` root.

Folder and file names follow [Naming](Naming.md).

## Models in the core and the template

- **Reward kinds:** `RewardService` grants items through every registered `IRewardHandler`. Rewards adds
  `CurrencyRewardHandler`, Advertising adds `AdRemovalReward`, IAP adds `IAPPackPurchaseHandler`, each from its own
  installer. A new kind is a new handler and one registration; `RewardService` does not change.
- **Rewards** (`Assets/Game/Shell/Persistent/Runtime/Rewards`): `Wallet`, `WalletSpend`, `RewardService`,
  `RewardClaims`, presenters, `RewardAnalyticsObserver` and an installer, one job each.
- **Startup steps:** each step is its own `GameFlowStep` type and asset in `Shell/Shared/Configs/Flow/Steps`; the
  pipeline lists them, so a step is added or removed without changing the others.
- **A mode of the template:** `Gameplay/Examples/Mission` on `template/level-base` (its README, "Making another mode
  feature").

## Check

Before reporting a feature done, answer with evidence: adding one more variant needs which files? Removing the
feature deletes which folder and which entry? A step that answers "edit file X of another part" is a split to fix.
Then compare the diff with the `Parts` table of the plan ([Workflow](Workflow.md#3-plan)): a file, a call between
parts or a literal value the table does not hold is fixed, or reported with its reason.
