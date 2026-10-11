---
knowledgeType: standard
topics: unity editor, authoring workflow, editor ui, property drawers, lists, quick actions, simulation, configuration selectors
scope: unity architect module-owned editor surfaces
claimState: approved
confidence: high
verifiedAt: 2026-10-11
evidence: user-approved configuration-selector policy on 2026-10-11; approved Editor policy, Unity GUI.Box reference source, compiled shared-list fix, and user confirmation on 2026-09-23 that the reported field interaction now works
freshness: policy-bound
invalidatedBy: an approved policy change, changed Unity or shared-control behavior, current source evidence, or a contrary user observation; historical test claims remain host-specific
---

# Editor Authoring Workflow Standard

## Problem and context

Reusable modules became harder to adopt when their Editor surfaces exposed raw
serialized arrays, scattered creation actions across Inspectors, or required a
user to know that an abstract configuration field needed a project-owned
subclass. Other tools repeated project discovery during repaint and became
slow as the project grew. A tool can compile and still leave first-time setup
unclear, unsafe, or unnecessarily manual.

## Invariants

- Add an Editor tool only when it shortens a real, recurring authoring or
  diagnostic workflow.
- Organize the UI by domain ownership and the shortest correct adoption path,
  not by the order of serialized fields.
- Never imply that generated project logic is production-ready. Generated
  adapters that can grant, verify, publish, delete, or otherwise commit state
  must fail closed until the project implements them.
- Keep rendering bounded and snapshot-driven. Apply the separate
  [Editor UI Performance Boundary](editor-ui-performance-boundary.md) whenever
  discovery, type lookup, validation, or project state is involved.
- Preserve an explicit extension point. Editor convenience must not couple a
  reusable package to a specific Game class, scene hierarchy, provider, or
  content folder.
- Use one shared visual grammar for Manager windows, inspectors, drawers, and
  popups: compact native-height controls, one page title, concise section
  headers, a clear primary action, and status at the bottom. Do not create a
  module-specific interpretation of the same key field, action hierarchy, or
  validation state when a shared pattern already exists.

## Design procedure

1. Classify the module as zero-configuration infrastructure, configured
   system, content-authoring workflow, or provider/platform adapter. Do not
   build a Manager for a few self-explanatory fields.
2. Write down the minimum successful setup sequence and every remaining manual
   external step before choosing controls. Make the primary Editor surface
   follow that sequence.
3. Prefer one discoverable entry point. For a non-trivial module Manager, use
   `Tools > Unity Architect > <Module> > <Module> Manager` unless an established
   module convention is more specific. A related asset Inspector may provide
   an **Open Manager** shortcut, but it must not become a second workflow.
4. Structure a Manager in this order when the concepts exist:
   configuration selection and creation, setup summary, primary authored
   content, required runtime ownership, optional integrations, collapsed
   advanced settings, then inline validation.
5. Present collections as compact, identifiable rows. Put full editing in a
   selected-item detail area, add search when the list can grow, and expose
   reorder/remove actions only when ordering or deletion is meaningful. Avoid
   expanding every serialized entry by default.
6. Use labels that explain the action and current state. Distinguish
   **Create**, **Replace**, **Repair**, **Refresh**, and **Open**; do not leave a
   generic button whose side effect is unclear. Show a concise summary of
   assigned assets and missing required ownership near the top.
7. For asset creation:
   - create a concrete `ScriptableObject` asset directly;
   - never try to instantiate an abstract contract;
   - discover concrete project implementations lazily with cached `TypeCache`
     results when the user opens the creation action;
   - when no implementation exists, offer generation only if a safe editable
     project script can be produced;
   - after successful compilation, create and assign the generated asset when
     that removes a repeated manual step;
   - start file selection from the owning configuration or script directory,
     detect duplicates, and never silently overwrite an existing asset.
8. Generated project scripts must identify the unfinished responsibility and
   use a safe default. Purchase fulfillment and server verification, for
   example, return `Deferred`; they never return a successful grant or verified
   result before project code performs the real work. Never generate secrets,
   credentials, or a fake claim that provider-console setup is complete.
9. Use `SerializedObject`, `SerializedProperty`, and Undo for authoring changes.
   Disable mutations during Play Mode when they can race runtime state. Make
   create, register, repair, and synchronization operations safe to rerun and
   able to detect existing state.
10. Show validation next to the affected workflow. Identify the asset, ID,
    address, provider, or dependency that needs attention and offer a repair
    action only when the repair is deterministic and safe. Reserve modal
    dialogs for confirmation or an operation result that requires attention.
11. Keep `OnGUI`, `OnInspectorGUI`, and property drawers limited to cached
    state, serialized drawing, and bounded local checks. Refresh discovery on
    enable, an explicit action, or the narrowest authoritative event; debounce
    broad event bursts and unsubscribe window-owned callbacks symmetrically.
    While a text control is active, update its owned draft or document value
    directly and debounce derived list/snapshot rebuilding until input settles.
    Do not replace the active row collection from inside that row's draw call
    on every keystroke.
12. Validate the complete workflow in proportion to risk: compile every
    affected Editor and test assembly, test non-obvious creation and safety
    invariants, inspect the current console, and perform a manual visual and
    interaction pass. Compilation alone does not prove that layout, wording,
    focus, scrolling, or responsiveness is acceptable.

## Shared visual and quick-action grammar

- Start Manager windows with a page title and one sentence describing the
  owned workflow. Keep configuration selection near the top, selected-item
  detail in the main area, and one clipped status row at the bottom.
- Default to Unity's native control height. Use a slightly taller button only
  for the one primary action in a section; avoid rows of equally dominant,
  oversized buttons.
- Never paint placeholder text over an editable field. Show inherited,
  resolved, or fallback values on a separate mini-label so pointer input and
  focus remain owned by the real control.
- Lists use compact summary rows and a separate selected-item detail surface.
  In a side-by-side Manager layout, expand the list viewport to the remaining
  window height, as in Localization Manager. Give the detail pane independent
  scrolling; avoid an enclosing page scroll that lets the list collapse to its
  minimum height. Retain reachable stacked content at narrow window widths.
  Foldout arrows, drag handles, labels, and row actions must each own distinct
  layout and hit-test space; clicking the summary selects, while a dedicated
  foldout/action rectangle expands, edits, or removes. One click target must
  never perform two of those meanings. Remove reordering when order has no
  behavior.
- Classify each collection before drawing it. A selectable summary uses one
  shared selection treatment and either one line or a primary/secondary pair;
  an editable or reorderable row reserves separate drag, foldout, content, and
  action rectangles; a foldout keeps only identity and status collapsed; a
  read-only diagnostic may use a card but must not look clickable. Do not
  invent a different row grammar because the owning module has different data.
- Keep stable identity in the primary list line. Put type, size, provider,
  price, or other supporting state in a secondary line or a compact badge.
  Preserve the full value in a tooltip when a visible summary is shortened.
- Treat `240`, `280`, `320`, `480`, `680`, and `780` pixels as the shared
  Editor-width acceptance matrix. At every width, owned rectangles remain
  non-negative and non-overlapping, the selected detail remains reachable,
  and essential actions either fit, shorten with a tooltip, or move to a
  vertical/overflow layout. A horizontal scrollbar is not a repair for an
  ordinary selectable list.
- Give each section at most one primary action. Secondary controls use native
  height and concise verb labels; icon-only controls require a tooltip.
  Button width is content-measured rather than fixed below its label width.
- Treat each horizontal or vertical action group as one geometry contract.
  Measure every member with its rendered style, then give the group the width
  of the longest complete label. Never abbreviate, ellipsize, or clip a button
  label merely to equalize the group; a longer label expands every button in
  that visual group. Keep semantic primary and secondary styling, but do not
  mix a tall primary button with a native-height secondary button on the same
  row. Do not let spare GUILayout space stretch a button unless that row is an
  explicit stacked or single-call-to-action layout.
- Preserve a usable field before preserving a horizontal action row. At a
  narrow width, move the action group to another line, stack it, or place it in
  an intentional overflow surface; never shorten button labels or squeeze the
  editable control until its value or keyboard focus is unclear. Editable
  fields must expose native caret/focus or a shared focus accent, while
  read-only values remain visually distinct.
- Keep small selectors and picker popups anchored to their owning control.
  Center multi-field creation popups in the owning Editor surface and let Unity
  clamp them to the available display so they do not appear to drift below a
  toolbar or list item.
- Put recurring global actions in a small main-toolbar dropdown only when the
  public toolbar API is available. The toolbar shows the domain noun, such as
  **Scenes** or **Data**; the dropdown contains the action list. Do not require
  opening an intermediate utility window merely to select one action.
- A device/provider interaction that normally owns a phone surface—store
  purchase, ads, consent, notification permission—should use an Editor-only
  Game-view simulation when repeated presentation testing is valuable. Match
  the real interaction hierarchy, respect safe areas and small Game views,
  keep callbacks one-shot, and clearly identify simulated behavior. It does
  not replace provider sandbox or target-device evidence.

## Property drawer contract

- Keep control-ID allocation in the same order across Layout, input, and
  Repaint. `GUI.Box` allocates a passive control ID before its own Repaint
  guard; calling it only during Repaint shifts the IDs of subsequent fields.
  Call it on every event, or use a purely visual drawing API inside a Repaint
  guard. Never treat control-allocating GUI calls as paint-only operations.
- When a creation popup works but selected-item fields lose caret or drag
  selection, compare the controls drawn before the fields, especially shared
  lists and event-dependent calls. Inspect control identity before changing
  native field styles or adding focus management. Acceptance includes caret
  placement, drag selection, and copying a substring, not just changed text.
  For these visual Editor corrections, follow the user's preference for a
  small source fix, affected compilation, and user-performed interaction
  verification; do not create temporary UI test assemblies by default.
- Keep shared property behavior in stateless Editor UI primitives, not a base
  `PropertyDrawer`. Module drawers continue to own their domain validation,
  picker content, and state transitions while sharing geometry, selector
  states, tooltip handling, authoring disable rules, and multi-object apply.
- Pair every `EditorGUI.BeginProperty` with `EndProperty`, preserve the incoming
  `GUIContent` label and tooltip, and restore temporary GUI state such as
  `showMixedValue`, colors, and enabled state before returning.
- Put a stable control name on the concrete editable control, not on a generic
  `PropertyField` wrapper whose decorator or custom drawer may consume it.
  Prefer Unity's native labelled text and numeric controls so one native control
  owns label association, pointer hit testing, keyboard focus, caret, selection,
  double-click, and drag selection. After an intentional state transition such
  as opening a creation popup or starting Rename, keep a one-shot focus request
  pending until the named concrete field has been drawn during `Repaint`; then
  clear the request, call `FocusTextInControl`, and request exactly one follow-up
  repaint. Cancel the pending request on a real `MouseDown` before drawing so it
  can never steal focus from the user's click. Do not apply text focus during
  `Layout`, poll focus every frame, synthesize `hotControl`, or place an input
  overlay above the native field. Any additional focus accent must remain a
  `Repaint`-only visual and must not replace native interaction feedback.
- Draw mixed values as mixed. Do not reinterpret them as empty or missing, and
  do not silently normalize, repair, or overwrite an invalid serialized value
  merely because the Inspector repainted.
- Use the same selector-state taxonomy everywhere: **Normal** is a resolved
  value, **Empty** means the serialized value is truly empty, **Loading**
  preserves and displays an assigned value while its snapshot is pending,
  **Missing** means the assigned identity is absent from a ready snapshot,
  **Ambiguous** means more than one entry owns it, **Error** means the owner or
  schema cannot validate it, and **Mixed** remains a native multi-object mixed
  state. Duplicate or invalid picker rows may stay visible for diagnosis but
  must not be selectable.
- Validate the declared serialized property type before drawing. The error
  surface and `GetPropertyHeight` must use the same state and height; normal,
  warning, rename/edit, and mixed states must not disagree between Layout and
  Repaint events.
- Use responsive property geometry with distinct label, control, action, and
  message rectangles. At narrow widths place the label or action on another
  line instead of shrinking the value control below a usable width.
- Apply a picker selection to all selected targets with one meaningful Undo
  record. Validate every target and property path before changing any target;
  no target may be left partially updated because a later target was invalid.
- Disable authoring mutations while the Editor is entering or running Play
  Mode, or while an owning operation is busy. Read-only state and actionable
  validation remain visible.
- Keep discovery, catalog refresh, type lookup, and deep validation out of both
  `OnGUI` and `GetPropertyHeight`. Those methods consume the same invalidated
  snapshot. Opening a picker or pressing Refresh may explicitly rebuild it.
- A guarded identifier such as a save key remains read-only after creation.
  Empty state may expose **Generate**; an assigned value enters an explicit
  **Rename** draft and commits only through **Save**. Cancel preserves the
  serialized value.

## Config and Catalog Selection

Policy approved 2026-10-11. This section extends authoring requirements; it does
not establish that all existing project fields already comply.

- Use a dropdown, searchable picker or typed asset field for a reference whose
  valid options already exist in a config/catalog. Use a searchable picker when
  the list is large. Keep the stable ID/reference as storage; display names are
  presentation and must not become identity.
- Resolve choices from the selected owner. Profile choices come from that config;
  login-provider choices come from the selected cloud's supported composition;
  platform/environment choices come from the corresponding authoritative source.
  Do not scan unrelated configs or copy a fixed list into each Editor surface.
- Refresh options when the owning config, relevant entries or Undo/Redo changes.
  Revalidate a selection when it commits, including after the owner changed while
  the picker was open. Keep asset/remote discovery out of repaint.
- Apply the existing Normal/Empty/Loading/Missing/Ambiguous/Error/Mixed states.
  A missing ID remains visible, duplicates cannot be selected, and an empty list
  explains how to create or configure choices. Never overwrite a broken reference
  with the first option or treat a pending lookup as a missing assignment.
- Changing the parent config/provider must revalidate dependent fields. Preserve
  invalid stored identities and explain how to reselect; do not silently change
  accounts, environments or persisted IDs. Rename/delete workflows must disclose
  affected references and use an explicit compatible migration where needed.
- Keep valid selections serialized and Undo-aware. A display-name change or list
  reorder must not change the selected identity. Multi-object editing must use
  compatible choices and preserve mixed values or explicitly remain unsupported.
- When manual entry is unavoidable, explain where the value comes from, validate
  what can be checked locally, and distinguish local format checks from external
  existence or access verification. Editable configuration is not authorization.
- Document each important selector's source, scope, empty/invalid behavior and
  default. Verify actual selection in its production Inspector/Manager when
  changing interaction; compilation alone does not prove that the control works.

## Review questions

- Can a first-time consumer identify the next required action without reading
  the implementation?
- Does every visible field affect behavior, validation, or an intentional
  advanced path?
- Can existing project-owned implementations be selected and newly required
  ones be created without fake success?
- Are missing dependencies, registrations, and cross-asset conflicts reported
  where the user can act on them?
- Does repaint perform only bounded work, and can every cache be invalidated by
  the state that owns it?
- Do drawers preserve mixed values, Undo, serialized state, label tooltips, and
  equal draw/height state across the complete width matrix?
- Are unrelated project content and provider credentials left untouched?

## Failure modes and boundaries

- A polished Manager is still unnecessary overhead for zero-configuration
  infrastructure or a one-time composition call.
- Automatic asset generation is unsafe when the tool cannot know the owning
  game behavior or choose a fail-closed default.
- A **Repair** button must not guess between materially different project
  policies or modify external provider settings it cannot verify.
- Hiding advanced fields is useful only when their defaults are safe and their
  effect remains discoverable.
- Editor authoring does not replace Runtime Debug for recurring device-only
  state, nor does an Editor simulator prove native SDK or target-device
  behavior.

## Validation evidence

The IAP Manager applies this workflow with a compact product list, setup
summary, inline validation, debounced project discovery, concrete-type asset
creation, and generated purchase/verifier adapters that default to `Deferred`.
The affected Unity Editor and test assemblies compiled, and all 18 focused IAP
EditMode tests passed, including five tests that lock the generated-script
safety behavior and class-name handling.

The separate Editor performance audit covers repeated repaint failures across
Privacy, Audio, Scene, Settings, UI Navigation, Localization, Package Setup,
and Advertising. Those findings remain the source of truth for discovery and
cache performance rules.

The shared Editor UI grammar, cross-surface button groups, and IAP/Localization
field changes were imported by Unity at source hash
`de2d4d8e5f9ed902d9dab4584c71d31afe8f523cd34a825f04c0ca863932ac89`
on 2026-09-04 with zero compiler errors and zero warnings. The focused run
passed 37/37 Editor UI contract cases and 17/17 IAP workflow cases. It covers
full-label group-width accumulation, longest-label expansion, and zero managed
allocation across a warmed 1,000-iteration accumulator loop. Direct visual
inspection remains pending; toolbar interaction, narrow-window appearance,
Game-view presentation, and target-device performance still require their
respective visual or device evidence and are not inferred from compilation.

The earlier follow-up that consumed text focus during `Layout` was invalidated
by a repeated manual failure on 2026-09-05. Compilation and geometry tests had
passed, but they did not exercise `MouseDown`, `MouseUp`, keyboard input, or
native text-editor ownership. Do not reuse that `Layout` focus pattern.

The follow-up shared-control implementation was imported by Unity at source hash
`4bd0c790921c0f14b24c395a8881756f16e9afce33dd2be412c8ef88e38ec8e6`
on 2026-09-05 with zero compiler errors and zero warnings. The focused run
passed 112/112 EditMode cases: 38 Editor UI, 62 IAP, and 12 Save. Its Editor UI
fixture opens a real utility `EditorWindow`, sends value-rectangle `MouseDown`
and `MouseUp` events followed by printable keyboard events, and verifies that
the named TextField, TextArea, and DoubleField acquire focus and change value.
IAP creation, Localization Rename, SaveKey Rename, and picker searches use the
same one-shot rule: a real pointer press cancels pending programmatic focus;
otherwise focus is applied after the field is drawn during `Repaint`, followed
by one repaint. SaveKey draft state also survives unrelated project-change
notifications while remaining invalidated by Selection, Undo/Redo, Play Mode,
assembly reload, or a changed serialized source value. This evidence verifies
the shared native-control interaction path; host-specific visual quality and a
manual smoke pass of each production window remain separate boundaries.

On 2026-09-05, after that run, the user again reported that the production IAP
and Localization fields still could not be clicked normally and explicitly
deferred the repair. The production-host completion claim is invalidated; the
112 passing tests remain only their recorded fixture evidence. Do not infer
that the one-shot focus rule fixes those hosts, or claim a new cause from this
report. Reproduce the exact production-window interaction before resuming the
repair and retain it as an unresolved, user-deferred defect until then.

The 2026-09-22 follow-up attempted to add a shared focus accent to the named
TextField, TextArea, and DoubleField helpers. The user rejected that visual
workaround; it was removed and must not be reused as a caret repair.
Because the user then repeated the production-window failure, the
assurance boundary was raised from a shared-control fixture to the real IAP
and Localization manager windows. The production tests select an IAP product,
edit its Product ID, enter Localization key rename mode, edit the pending key,
and edit a locale value through real EditorWindow mouse and keyboard events.
Unity request `894cefafe2314374a2c768dfc166dedb` passed 102/102 Editor UI,
IAP, and Localization tests at source hash
`f1e7bfdbc72c4914f9dd4b0b2518a54fb5faaa86166c774de7d915be01467504`
with zero compiler diagnostics, skipped, or inconclusive tests. Manager
surfaces now also explain when Play Mode, compilation, or asset refresh has
intentionally locked editing instead of presenting silently inert fields.

Do not force `GUI.FocusControl` or `EditorGUI.FocusTextInControl` immediately
after drawing a TextField on its MouseDown event. That attempted repair cleared
keyboard control in the nested manager layouts and failed all three interaction
fixtures; native IMGUI focus handling passed after it was removed. Those tests
established only the recorded input assertions, not complete caret or selection
behavior. The later shared-list correction and user confirmation below supersede
the unresolved status of this specific defect.

The user then clarified that both production surfaces accept pointer input but
must expose the native text-editing state, especially the blinking caret and
character selection. A painted focus border is not an acceptable substitute:
it can look active while Unity's text editor is not. The shared text and number
helpers therefore use Unity's native labelled controls and styles without
synthetic pointer tracking or a replacement focus accent. TextArea keeps its
native editor and caret after a separately owned prefix label. The temporary
production interaction fixtures were removed at the user's request. The user
subsequently confirmed the shared-list correction below on 2026-09-23.

The shared property and list contract adds pure responsive geometry, reusable
selector/list rendering, explicit searchable-snapshot invalidation, and
multi-target string application. Focused contract fixtures cover bounded and
non-overlapping rectangles at the width matrix, content-measured and grouped
button widths, centered popup geometry, filter reuse/invalidation, and warmed
pure-geometry allocation. The historical Unity run passed all 38 Editor UI
tests with no skipped or inconclusive result, including the native pointer and
keyboard interaction fixture. This contract evidence does not by itself prove
host-specific visual quality or interaction latency.

## Project-specific assumptions

The follow-up comparison on 2026-09-22 isolated a source defect in
`EditorUiList.DrawSelectableRow`: its `GUI.Box` was inside a Repaint-only guard.
Both IAP product editing and Localization key editing draw this list before
their detail fields; the working IAP Create popup does not. Unity's reference
implementation of `GUI.Box` allocates a passive control ID on every call before
checking Repaint. The list now calls it on every event to preserve control-ID
ordering. On 2026-09-23 the user confirmed that the reported interaction now
works after this correction. Classification: verified project fix with user
manual acceptance, supported by source inspection and clean compilation.
The earlier keyboard-value tests did not establish caret/selection behavior.
Recheck this lesson if list drawing, control order, or Unity IMGUI changes, or
if the user reports a recurrence. It does not establish a repository-wide UI
audit or correctness of every other list consumer.
Reference: https://github.com/Unity-Technologies/UnityCsReference/blob/master/Modules/IMGUI/GUI.cs

This repository uses the `Tools > Unity Architect` menu root and keeps reusable
module authoring under module-owned Editor assemblies. Other projects may use a
different menu root, but should retain one clear entry point, the same ownership
boundaries, and fail-closed generation behavior.
