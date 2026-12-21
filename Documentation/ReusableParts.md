# Reusable Parts

Look here before writing a UI, reward, Shop or tutorial part: use the one that exists, and extend it when it almost
fits. The parts ship in the core package, so every game has them. The art, prefab, texts, timings, packs and tracking
placements stay in the game.

## What exists

Paths are under `Assets/UnityArchitect/Modules` unless they start with `Shell` (`Assets/Game/Shell`).

### Layout and controls

| Need | Use | Set up |
| --- | --- | --- |
| Tabs that switch pages with a slide, such as a home screen's bottom bar | `UGuiTabBar` + one `UGuiTabButton` per tab | [Tabs](../Assets/UnityArchitect/Modules/Presentation/README.md#tabs-and-pages) |
| A page that runs its presenters only while it shows, such as the Shop inside a tab | `UnityUIPageScope` | [Tabs](../Assets/UnityArchitect/Modules/Presentation/README.md#tabs-and-pages) |
| Pages to swipe that repeat, move on by themselves and show dots: offers, event banners | `UGuiPageCarousel` | [Carousel](../Assets/UnityArchitect/Modules/Presentation/README.md#page-carousel) |
| A long scrolling list | `UGuiVirtualizedListView` | [UGUI adapter](../Assets/UnityArchitect/Modules/Presentation/README.md#ugui-adapter) |
| Button, slider, toggle, switch, dropdown, spinner | `UGuiActionButtonView`, `UGuiSliderView`, `UGuiToggleView`, `UGuiSwitchView`, `UGuiDropdownView`, `UGuiLoadingSpinner` | [UGUI adapter](../Assets/UnityArchitect/Modules/Presentation/README.md#ugui-adapter) |
| Art that keeps its proportions, text outlines and glows, notch, tablet scaling | `UGuiImageSlot`, `UGuiTextStyle`, `UGuiSafeAreaFitter`, `UGuiAdaptiveCanvasScaler` | [UI Layout](UILayout.md) |

### Shop and packs

| Need | Use | Set up |
| --- | --- | --- |
| The Shop popup, and a button that opens it | `ShopView` with `ShopPackView` rows, `ShopOpenButton` | [Shop](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#shop) |
| A popup that sells one pack, such as Remove Ads, and the button that opens it | `PackOfferPopup*`, `PackOfferButton` | [Packs outside the Shop](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#packs-outside-the-shop) |
| Pack rows inside a popup or screen of the game's own | `PackOfferRow` on a `ShopPackView` | [Packs outside the Shop](../Assets/Game/Shell/Persistent/Runtime/IAP/README.md#packs-outside-the-shop) |

### Rewards and guidance

| Need | Use | Set up |
| --- | --- | --- |
| A coin counter; a place rewards fly to | `WalletBalanceView`, `RewardTargetView` | [Rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md) |
| A claim button, with or without an ad | `RewardClaimButton` | [Rewards](../Assets/Game/Shell/Persistent/Runtime/Rewards/README.md) |
| Tutorial steps with a highlight, bubble and hand | `TutorialOverlay`, `TutorialTarget` | [Tutorial](../Assets/Game/Shell/Persistent/Runtime/Tutorial/README.md) |

The level loop (win, lose, pause, HUD) belongs to the template of the game's genre; see [Templates](Templates.md).

## Adding a part

1. Search the tables above, then the module READMEs. When a part almost fits, add an optional field whose default
   keeps the present behavior instead of making a copy.
2. A new part starts in the game that needs it. It moves to the core when it holds no rule, text, art or id of that
   game and another game would use it unchanged. Say so and get approval first, because every game receives it.
3. When moving a script to the core, keep its `.meta` (GUID) and its serialized field names, so prefabs keep their
   links and values. Two scripts must never share a GUID in one project: delete the game's copy in the same commit
   that takes the new core version.
4. Leave route, placement and other id defaults empty; the game fills them in the Inspector.
5. Add a test, the set-up steps in the module's README and a row in this file.
