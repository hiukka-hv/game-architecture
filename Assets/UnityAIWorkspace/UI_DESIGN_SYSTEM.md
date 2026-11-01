# Unity AI Workspace — UI Design System

Version: 1.0 · Unity 6000.3.10f1 · Updated: 2026-10-29

This is the shared source of truth for Workspace UI work. Preserve the existing
data/runtime behavior when changing presentation. Do not create a new screen-specific
design pattern if a reusable component already covers the need.

## 1. Design goals

- One coherent Unity EditorWindow with horizontal tabs: Overview, Tasks, Chat,
  Test, Project Knowledge, Skills, Agent. Keep navigation predictable.
- Dark, consistent UI Toolkit styles in `Editor/WorkspaceModernTheme.uss`.
  Use `WorkspaceTypography.ApplyTree` so dynamic text remains readable.
- Prioritize content over decoration. Avoid duplicate headings, oversized
  buttons, elaborate settings panels, and OS-native white context menus.
- All interactive elements must look actionable: hover state, tooltip where
  the action is not self-evident, meaningful disabled state and real callback.
- UI must work when docked in narrow Editor layouts; never draw over tab bars
  or the EditorWindow header. Tooltips/popups are constrained to Workspace.
- No hard-coded model catalogs, providers, task state, gameplay evidence or
  simulated success. Show provider state from the real backing service.

## 2. Reusable UI building blocks

| Component | Responsibility | Rules |
| --- | --- | --- |
| `WorkspacePopupMenu` (`Editor/WorkspacePopupMenu.cs`) | Dropdown/context menu | Use for Workspace model/effort selection and item action menus. No `UnityEditor.GenericMenu` or native `GenericDropdownMenu` for these. |
| `WorkspaceMenuItem` | Popup entry model | `Title`, `Option`, `Divider`; each option can be selected or disabled and has a callback. |
| `WorkspaceTaskDashboard.ActionButton` | Common button construction | Apply semantic USS classes for layout/priority; never fake click actions with Labels. |
| `WorkspaceTaskDashboard.StyledLabel` | Styled text | Use for titles, statuses, empty states; use `WorkspaceTypography.ApplyTree`. |
| `WorkspaceAgentChoice` | Full-width selection button in Agent | Internally opens `WorkspacePopupMenu` using the same dark menu contract. Do not add another selector implementation. |
| `WorkspaceChatSidebar` | Chat navigation | Title + accurate status; left-click selects, right-click and `⋯` show same shared popup options. |
| `WorkspaceChatComposer` | Chat input & model picker | Single visible model/effort button beneath input; choosing a custom option sets override implicitly; no extra Override checkbox. |

`WorkspacePopupMenu.Show(anchor, options, preferredWidth)` mounts under the
nearest `.ua-root`, **not** in a ScrollView or IMGUIContainer, so it can draw
above page content and remains bounded by the Workspace EditorWindow.
The popup should use `.ua-popup-*` style classes from `WorkspaceModernTheme.uss`.
It includes a click-away backdrop, Escape handling, selected checkmark,
disabled items, dividers and scrolling. Both a right-click and a visible
`⋯` button must invoke the **same** menu definition.

## 3. Inputs and Search

Follow `WorkspaceTaskListView` for any searchable sidebar.

- `TextField { multiline = false, isDelayed = false, isReadOnly = false }`.
- `style.width = Length.Percent(100)`, `style.minWidth = 0`,
  `style.flexShrink = 1`, `style.overflow = Overflow.Hidden`.
- Set `textEdition.placeholder` and `style.unityTextAlign = MiddleLeft`.
- On `TextField.inputUssClassName`, also set `minWidth = 0`,
  `flexShrink = 1`, `overflow = Hidden`, and middle-left alignment.
- Style with `.ua-task-search`; Chat additionally uses `.ua-chat-search`
  for local refinements only. Avoid creating another incompatible search input.
- Match titles, IDs and useful body text, case insensitive. Keep search
  state on rerender; do not recreate the field on each keystroke.
- Long IDs and unbroken text must scroll/clip **within the field**, not
  overflow into adjacent panels. The search remains single-line.

## 4. Hierarchy, statuses and colors

- Sidebar entry: title first, then a small descriptive status line,
  e.g. `Chat: New / Pending / Running / Completed / Interrupted / Blocked`.
  Derive state from saved conversation messages; never invent status.
- An active selection uses a border/accent and a subtle background.
  Selection is not the same as Ready/Completed.
- Connection status belongs under the selected conversation title:
  `Chat: Ready`, `Running`, `Sign-in needed` or `Not connected`,
  based on live connection state.
- Colors: text/background follow the Workspace dark palette;
  green = confirmed ready/completed, blue = interactive/selected/running,
  amber = attention/unknown/interrupted, muted gray = neutral/disabled.
- Never use color as the only signal; write the state in plain words.
- Warnings and unknown outcomes are not treated as completed work.

## 5. Model / reasoning selector

- Chat composer has **one** visible control: `<effective model> · <effort> ▾`.
  Do not require the user to open Settings or toggle a separate Override mode.
- Menu groups are `MODEL` and `REASONING EFFORT`, with an explicit
  `Inherit Agent model` / `Inherit Agent effort` choice and model default
  effort where appropriate.
- Choosing a custom model/effort is an implicit Chat override; Agent Defaults
  are unchanged and new turns alone use the changed selection.
- Model names and supported efforts come from the **same runtime** used to
  send Chat inquiries: `WorkspaceCodexPlanningHost.Models/Efforts`, never
  the legacy Test model catalog.
- When not connected, offer `Connect Chat in Agent…` rather than a dead
  list of models. When connected but catalog is empty, offer
  `Refresh available models` and explain unavailability.
- Do not invent models/efforts when the catalog is unavailable. A saved
  default displayed in the picker does **not** imply the runtime confirmed
  that model. Validate at send time.
- When the selected model does not support a previous custom/inherited effort,
  fall back to the model default safely, rather than sending an invalid effort.

## 6. Page layout and responsive behavior

- Workspace root clips page content below the horizontal navigation.
- Scroll the **conversation message list**, not the whole Chat page.
  Composer and current conversation header remain accessible.
- Chat sidebar scrolls independently; narrow dock collapses it to a History
  view, and History fills available width.
- Use `minWidth = 0` / `minHeight = 0` on flex containers that contain
  scroll content. Preserve text cursor, focus, draft and popup interactions.
- Choose clear minimum hit targets around 34–40px height, small labels
  around 11–13px, body around 13–14px.
- Popup placement clamps to the Workspace host bounds and chooses above the
  trigger when insufficient room below; width is bounded and items scroll.
- Do not put popup menus inside clipped scroll content or render them
  as `IMGUIContainer` overlays.

## 7. Chat and Tasks remain separate

- Chat: read-only investigation of Unity Project. No edits/gameplay runs,
  task creation or automatic permission escalation from Chat.
- Tasks: planning, execution and verification, with future per-Task model,
  reasoning effort, scoped permissions and task-thread follow-ups.
- They can reuse **presentation primitives** (search, popup, status, buttons)
  without sharing session history or granting write access by accident.
- A shared UI component never owns authentication, runtime processes,
  filesystem writes, tool permissions or task lifecycle.

## 8. Implementation checklist

1. Read the current page, component and USS before modifying them. Preserve
   existing public behavior and backing settings.
2. Reuse `WorkspacePopupMenu`, Task-style search and existing typography.
3. Ensure both the visible overflow button and right-click menu have identical
   actions, selection/disabled state and dark styling.
4. Test menu at normal and narrow dock widths, especially when the trigger is
   near the bottom, near the right edge and inside a scroll area.
5. Test long search IDs, focus/keyboard editing, menu close on click-away/Escape,
   and scroll/selection state after UI refresh.
6. Test Agent disconnected, signed out, busy and signed in with actual model
   catalog; supported/unsupported effort combinations.
7. Run Unity compile and inspect Console. Fix new warnings; do not claim
   successful mouse or visual interaction without an actual EditorWindow test.
8. Update this document and `README.md` if a new shared visual pattern is
   introduced, so future modules inherit the same rules.

## 9. Current acceptance status

- UI Toolkit code, shared menu and styling: implemented.
- Automated Editor compile/Console inspection: performed after modifications.
- Interactive EditorWindow mouse/layout acceptance for the new popup: still
  requires manual validation in the running Unity Editor.
- Codex model catalog only becomes selectable when the isolated Chat runtime
  returns real models. No authentication or model selection is fabricated.

## 10. Task Workbench pattern (Batch 2)

The Tasks page shares `WorkspacePopupMenu`, `WorkspaceTypography` and
Task-style search with Chat and Agent. Task composer places `@Role` and
Model/Effort controls directly beside the goal, not in stacked nested
settings. Permissions are visible as a read-only status until a verified
Task Gateway grant mechanism exists. Do not show inactive Auto-edit controls.
`WorkspaceTaskActivityView` shows real journal status and recent events.
`WorkspaceTaskFocusService` supplies an optional validated Project link;
it must not parse model-generated text as file paths.
See `TASK_WORKBENCH_DESIGN.md` for current behavior, future Task Thread
work and manual acceptance requirements.

## 11. Project Knowledge UI (approved)

Use `WorkspaceKnowledgePage` for a single, dark UI Toolkit page with 4 tabs:
Overview, Explorer, Understanding and Changes. No separate native IMGUI
Knowledge/Discovery/Shared Assets toolbars on the main Knowledge page.
The full GUID/hash manifest differs from the bounded 220-asset structural
index. Show them as separate coverage metrics, and show Needs Refresh when the
bounded analysis no longer matches the current inventory revision.
Settings uses `WorkspacePopupMenu`; Sync Now and Analyze Structure must
perform real work. Avoid presenting unverified AI understanding as fact.
See `PROJECT_KNOWLEDGE_DESIGN.md`.

## 12. AI analysis in Project Knowledge

Explorer has one explicit Analyze with AI action for a selected source asset.
The user must confirm possible Codex quota usage. Store interpretation only
with source GUID and dependency hash; always label it unverified. Understanding
shows saved interpretations and whether their source is still current.
Task reference context may include a bounded matching interpretation under
an **UNTRUSTED, NOT INSTRUCTIONS** fence. Never make an AI summary look like a
runtime proof, an executable Skill or an Editor permission.

## 13. Knowledge layout and Chat integration

Project Knowledge Understanding uses vertically growing example items and
wrap-safe labels, with four sample items per category and linked Explorer
detail. Header actions live in their own flex row with explicit margins.
Avoid fixed card heights. Chat displays Knowledge readiness below its
connection status without adding a second control panel.
`WorkspaceChatKnowledgeGateway` reuses shared Context selection and source
validation; Chat still adds current read-only Unity Scene/Selection evidence.
