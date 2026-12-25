# Presentation

Presentation provides engine-independent interaction contracts, a shared Unity
scope lifecycle, and a separately adoptable UGUI adapter without owning a
game's visual identity, content, audio keys, or haptic policy.

The package boundary follows the assembly boundary:

- `com.unityarchitect.presentation` owns Domain contracts and `UnityUIScope`.
- `com.unityarchitect.presentation.ugui` owns the current UGUI adapter and
  depends on the base package.
- `com.unityarchitect.presentation.localization.ugui` optionally connects
  TextMeshPro text ownership to Localization without changing either base.
- `com.unityarchitect.presentation.mvp` optionally connects one MVP
  `ViewRoot` to the nearest shared UI scope without changing either base.

The base package has no dependency on UGUI, UI Navigation, Localization, MVP,
Audio, Haptics, or Game. UI Navigation may depend on the base package, but
Presentation never depends back on Navigation.

## Engine-independent contracts

`AsyncInteractionGate` allows one asynchronous interaction to own an operation
at a time. Its disposable lease releases ownership exactly once, including
during repeated disposal and owner shutdown.

`IActionButtonView` exposes label, visibility, interactability, busy state,
and click notification without Unity UI or TMP types. Presenters can therefore
use a future UI Toolkit adapter without changing application behavior.

`ISliderView` and `IToggleView` expose value, visibility, interactability, and
semantic user-change events without Unity UI types. Presenter writes use
no-notify methods, preventing model-to-view synchronization from feeding back
into user-input handlers.

`IUiTextContent` owns literal text mutation for one text element. Controls such
as ActionButton delegate label writes through this contract, allowing an
optional integration to clear or replace localization state without adding a
Localization dependency to Presentation.
`UnityLocalizedText` is that optional implementation when the Presentation
Localization UGUI package is installed.

`ILocalizedUiTextContent` extends the same technology-neutral boundary with a
localization key and formatting arguments. A game view can drive localized
copy without referencing the optional Localization UGUI implementation.

`IOptionSelectorView` exposes a stable ordered option list, selected index,
visibility, interactability, and semantic user selection. Presenter writes do
not notify user-selection handlers, so synchronization cannot loop back into
settings mutation.

`IUiSensoryFeedbackService` accepts a semantic `UiSensoryFeedbackCue`. The
consuming game maps those cues to audio, haptics, or a no-op policy. Visual
outcomes such as inline messages, toasts, banners, and dialogs remain outside
this sensory contract.

`IUiScopeParticipant` is the automatic lifecycle extension point for UI
objects. Its declared order controls cross-category initialization and enter;
participants sharing an order must remain independent.

## Unity UI lifecycle

`UnityUIScope` is the single lifecycle coordinator exposed to a Screen, Popup,
or other UI root. It discovers `IUiScopeParticipant` components below the
nearest scope, including inactive objects, and initializes and enters them in
declared order. Exit, rollback, and disposal run in reverse order. Nested scopes
retain their own participants, so consumers never maintain a serialized
participant list.

Generated UI Navigation popups place one `UnityUIScope` on their root and drive
it through the navigation lease lifecycle. Presentation does not reference UI
Navigation; the dependency remains one-way from the optional navigation
adapter to this generic scope.

An MVP object needs only its normal `ViewRoot` plus
`UnityMvpUiScopeParticipant` from the optional Presentation MVP integration.
The adapter runs presenters at order `100`; Localization may bind content at
order `0`, and sensory feedback may attach at order `200`. Ordinary text,
non-MVP objects, and Navigation Only targets do not receive this component.

## Quick start

```csharp
// 1. Put UnityUIScope on the Screen/Popup root; participants below it are found automatically.
// 2. Write a participant: Order picks where it sits (0 localization, 100 MVP, 200 sensory feedback).
public sealed class MyParticipant : MonoBehaviour, IUiScopeParticipant
{
    public int Order => 150;
    public void Initialize(IServiceProvider services) { /* resolve services */ }
    public void Enter()   { /* subscribe */ }
    public void Exit()    { /* unsubscribe */ }
    public void Dispose() { /* release */ }
}

// 3. Register one IUiSensoryFeedbackService (the game maps cues to audio/haptics) when
//    UGuiButtonSensoryFeedback is used; an optional ILogService receives its failures.
services.AddSingleton<IUiSensoryFeedbackService>(_ => new MySensoryFeedback());
```

The owner of the scope (UI Navigation, or your own code) calls `Initialize`, `Enter`,
`Exit` and `Dispose`. A failure while entering rolls back the participants already
entered; failures while exiting or disposing are collected and thrown as one
`AggregateException`. When Unity destroys the object, a disposal failure appears in
the Console because `OnDestroy` cannot return it to a caller.

## UGUI adapter

The `UnityArchitect.Platforms.Unity.UGUI.Presentation` assembly is the current
production adapter:

- `UGuiActionButtonView` adapts a Unity `Button`, TMP label, optional busy
  indicator, and motion component to `IActionButtonView`. It discovers an
  `IUiTextContent` beside its label and otherwise preserves the direct TMP
  fallback for existing prefabs.
- `UGuiTextContent` is the default literal-text implementation for UGUI labels.
- `UGuiSliderView` and `UGuiToggleView` use native Unity controls as their
  input and range/state bridges while exposing the technology-neutral
  value-control contracts.
- `UGuiSwitchView` implements the same `IToggleView` contract for an animated
  on/off switch. Native `Toggle` remains the input/state bridge while the
  switch owns handle position, unscaled motion, and listener lifecycle. Its
  track art delegates to the shared visual-state view.
- `UGuiDropdownView` adapts a native TMP dropdown to `IOptionSelectorView`.
  The consuming presenter owns stable display names and option ordering.
- `UGuiVirtualizedListView` adapts a vertical `ScrollRect` to a bounded pool
  of fixed-height item instances. The caller supplies the item count and a
  binder; only visible items plus configured overscan are positioned and
  rebound. Item content remains project-owned and may include nested text
  prefabs that connect directly to their nearest UI participants.
- `UGuiToggleVisualStateView` is the focused art-state owner for Toggle and
  Switch prefabs. It binds multiple Images and child objects to exactly Off,
  On, or Disabled without putting sprite choices or child activation in
  control code. It is not a required layer on other controls. An image binding
  with no Disabled entry keeps its On or Off art while disabled, so a popup
  that blocks input during its show or close transition does not change it.
- `UGuiActionButtonMotion` owns responsive transform, tint, and alpha motion.
  Keep its native Unity Button transition at `None` so the two state owners do
  not compete. Motion handles pointer, selection, submit, pressed,
  release-overshoot, disabled, and busy behavior with unscaled time.
- Slider and TMP Dropdown keep their native selectable transitions, while the
  virtualized list has no control-level state owner. Their project-owned prefab
  variants may replace sprites and child art directly.
- `UGuiActionButtonMotionConfig` keeps project-owned motion tuning outside
  reusable code.
- `UGuiLoadingSpinner` is an optional unscaled busy indicator for project-owned
  prefab variants; the base ActionButton does not require it.
- `UGuiButtonSensoryFeedback` is an `IUiScopeParticipant`. Placing it below a
  `UnityUIScope` is sufficient for listeners and in-flight sensory feedback to
  be entered, cancelled, and released with that scope.
- `UGuiTextStyle` is one look for text: an outline color or glow as a TMP material preset per font, and
  optionally the mockup's face color and font size (with a minimum, the text auto sizes between them).
  `UGuiTextStyleBinding` keeps a text on it: when a localized font replaces the text's font, the text gets the
  style's preset for that font. Texts that share a style share its materials; it shows in the Editor too.
  A build may hold two copies of one font, such as the localized font profile's copy in Resources and a prefab's
  copy in an Addressables bundle. A text on the other copy still gets the preset of the font with the same name,
  as a runtime copy drawn from that copy's atlas; so keep font asset names unique.
- `UGuiImageSlot` sizes an Image from its sprite whenever the sprite changes (native size, or native size shrunk
  into a box) so art set by code or data keeps its proportions. The sprite saved in the prefab is the demo shown
  while editing. `UGuiLayoutChecks` finds stretched art, slots without a demo and texts without a style for a
  game's content tests, and **Tools > Unity Architect > UI > Mockup Overlay** lays a mockup over the prefab open
  in Prefab Mode. See [UI Layout](../../../../Documentation/UILayout.md).
- `UGuiTabBar`, `UGuiTabButton` and `UnityUIPageScope` switch the pages of one screen; `UGuiPageCarousel` slides
  through pages that repeat. See the two sections below.
- `UGuiSafeAreaFitter` and `UGuiSafeAreaUtility` own safe-area adaptation. `Refresh` of the fitter and of the canvas
  scaler below skips a frame whose screen size is 0; `Apply` still rejects such a size.
- `UGuiAdaptiveCanvasScaler` configures a sibling `CanvasScaler` for
  `ScaleWithScreenSize` plus `Expand`, using `1920x1080` in landscape and
  `1080x1920` in portrait by default. This avoids a single width/height match
  compromise on phone and tablet aspect ratios; keep edge-to-edge backgrounds
  outside the safe area and place interactive or readable content inside it.

Typography is intentionally not centralized in a Presentation theme. A prefab
or project-owned variant owns its layout; its font size, material and color come
from the project's own text styles. Localization owns content and may route locale-specific fonts
through its own authoring/runtime boundary.

Concrete Slider, Toggle, and Switch prefabs remain project-owned control atoms.
They do not embed a renderer-specific or localized label. Labeled rows and
composites reference the project's shared text prefab as a nested prefab
instance instead of duplicating text or localization components. This
preserves package independence while letting typography, localization, and
visual defaults propagate through prefab composition.

The virtualized list currently targets fixed-height vertical rows. Variable
height, grids, selection state, async paging, and item-specific interaction are
consumer policies layered on top of the binder; they are not hidden inside the
base component. UI Toolkit remains a future adapter candidate rather than a
dependency of this UGUI implementation.

## Tabs and pages

`UGuiTabBar` keeps one tab selected and shows only its page, sliding the new page in from the side of its tab.

1. Lay the pages over each other in one parent. Give each a `RectMask2D`, so a background wider than the screen does not
   show over the page beside it during a slide.
2. Add a `UGuiTabButton` per tab: **Button**, **Page**, and the parts shown only while selected, idle or locked.
   **Face** rises by **Selected Rise** while selected; **Layout** switches between **Idle Width** and **Selected
   Width**. **Locked** stops the tab from being selected.
3. Add `UGuiTabBar` to the bar, list the tabs in order and set **Default Tab**. **Slide Duration** 0 switches at once.
4. A page with presenters of its own gets a `UnityUIScope` and a `UnityUIPageScope`; list the page scope as a
   participant of the screen's navigation lifecycle bridge. Its presenters, and their show tracking, then run only while
   the page shows.

From code: `Select(index)` (false for a locked tab), `SelectedIndex`, and `Selected` after each change.

## Page carousel

`UGuiPageCarousel` shows one page at a time, repeats endlessly both ways and moves on by itself.

1. Put it on an object with a raycast target as large as the swipe area, and the pages below it at the same place. No
   mask is needed: the hidden pages wait off the screen.
2. Optional dots: assign one **Dot** image in a parent of its own and both dot sprites. It is copied per page,
   **Dot Spacing** apart and centered on the parent, so the parent has no layout group.
3. Call `Show(pages, first)` with the pages to slide; the caller hides the others. One page shows no dots and stays.
4. Set `Locked` while a page must stay, such as during a purchase. `PageShown` reports each page that becomes the shown
   one, the first included.

**Auto Next Seconds** 0 waits for a swipe. A finger that rests on the pages holds them.

## Adoption

Install `com.unityarchitect.presentation` for the contracts and shared scope
lifecycle. Install `com.unityarchitect.presentation.ugui` when the project uses
the current UGUI adapter; it declares Unity UI as recorded in
`package-requirements.json`. Reference the UGUI assembly and create
project-owned prefabs/config assets. Most reusable components use the default
Inspector. `UGuiToggleVisualStateView` adds one focused Inspector preview for
Toggle and Switch: changing Off, On, or Disabled immediately updates bound art;
Off and On also update the native Toggle state and Switch handle position
through the same runtime view path. Preview is Undo-aware and disabled during
Play Mode.
Install `com.unityarchitect.presentation.localization.ugui` when TMP labels
need searchable localization keys. Place one `UnityLocalizationScope` below
the owning `UnityUIScope`; it is discovered and driven automatically.
Install `com.unityarchitect.presentation.mvp` only for UI roots that use MVP.
Place its participant beside each owned `ViewRoot`; no manual scope list or
global UI registry is required.

A consuming game must register one `IUiSensoryFeedbackService` implementation
when button sensory feedback is enabled. The implementation may require
project audio, haptics, Addressables, or platform configuration; those
dependencies do not belong in this module.

The UGUI Editor assembly holds the Editor commands `prefab.apply` (build or change a prefab from a list of
operations), `prefab.check` (layout and naming rules) and `prefab.render` (PNGs at several screen sizes), run through
the [Automation bridge](../../../../Tools/UnityArchitect.Automation/README.md#editor-commands).

No UI Toolkit adapter is implemented yet. A future adapter belongs in its own
package and should be added only after a real screen-level consumer proof
implements `IActionButtonView` without changing presenters or Foundation
lifecycle ownership.


Toggle visual-state authoring and preview are disabled while entering/running
Play Mode, compiling or importing. The preview commit rechecks this boundary
and validates the visual configuration before recording Undo or changing any
objects. Read-only validation remains available.
