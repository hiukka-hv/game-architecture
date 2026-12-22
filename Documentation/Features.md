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
| Variant | One class (and its asset) per kind: each reward kind, each step, each mode | Code of other variants |
| Coordinator | Calls the parts in order and raises the feature's events | Work of a part |
| Presentation | Prefab, View and Presenter | Rules or saved state |
| Observer | Listens to events: analytics, tracking, sound, haptics | Being called by the logic |
| Contract | The interface or event other features use | Exposing classes inside the feature |
| Installer | Registers the parts (`GameFeatureInstaller`, a `GameFeatureSet` entry) | Logic |
| Tests | One test class per part | Testing several parts through one |

## Rules

1. **H1** One class does one job of the table above. A file named after a job (`Mode.Payment.cs`) is a separate job: make
   it its own class. A config holds only the values of the part that reads them ([Naming](Naming.md#configs), D23).
2. **H2** Each variant is its own class with its own asset, behind one contract the feature calls. The feature never
   special-cases a variant by type (`is X`, a `switch` on a kind): what differs lives in the variant.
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

## Folders

Where a function sits and which file goes where is [Naming](Naming.md#folder-layout) D13. Inside a function,
shared parts go by kind; each variant that has more than one file gets a folder of its own holding all of them:

```text
<Scene>/<Function>/
├── Runtime/             the contract, the coordinator and the shared parts
│   └── <Part>/          a shared part with several files (Presentation, Tracking, Remote, ...)
├── Configs/  Prefabs/  Art/  Audio/      shared assets
├── <VariantA>/          everything of one variant: its class, config, prefab, art, audio, tutorial
├── <VariantB>/
├── GameFeatures/
└── Tests/
```

- Adding a variant copies a variant folder and registers it; removing one deletes its folder and its entry.
- A variant with a single file (one class, or one class and its asset) stays in `Runtime` and `Configs`.
- Inside a variant folder, files split by asset kind (`Runtime`, `Art`, ...) only when it holds several kinds and
  more than a few files.
- The core already does this for providers: `Modules/Advertising/Providers/AdMob` and `.../MAX` each hold one
  provider whole.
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
