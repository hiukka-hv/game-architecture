---
knowledgeType: archived
topics: unity editor, field interaction, historical evidence
scope: historical Editor authoring validation and assumptions
claimState: archived
confidence: high
verifiedAt: 2026-10-14
evidence: verbatim validation evidence and project-specific assumptions extracted from the Editor standard
freshness: manual
invalidatedBy: corrected source records or transcription; not current runtime evidence
---

# Editor Field Interaction History

## Reading boundary

Archived on 2026-10-14. This date verifies document extraction only, not a new
compile, test or user acceptance. The source includes broader Editor validation
context as well as the field incident; it is retained to avoid losing evidence.

The September 23 shared-list correction and user acceptance supersede the
specific earlier unresolved IAP/Localization field report, not all Editor UI
claims. Passing helper tests never established complete native caret/selection
behavior. Historical repair and deferred-work instructions below are not active
authorization. Use the [Editor standard](editor-authoring-workflow-standard.md)
for current authoring rules; read this history when investigating recurrence or
checking the provenance and limits of those rules.

## Original evidence and assumptions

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
