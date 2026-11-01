# Unity AI Workspace — UI layout and interaction acceptance

Updated: 2026-11-01. Reference: Unity 6000.3.25f1, project game-architecture.

## Scope
UI only. Do not change Agent runtime, Task Journal, execution permissions, gameplay, or MCP transport semantics during this UI pass.

The supported EditorWindow is **Tools > Unity AI Workspace > Open**. Primary pages:
Overview, Chat, Tasks, Modules, Project Knowledge, Skills, Agent, MCP Connections.

## Applied code improvements
- Modules: explicit discard confirmation for dirty drafts before new/duplicate/selection/archive/navigation; compact two-pane layout stacks when narrow.
- Chat: preserve the reader's scroll position when new messages arrive unless the reader is already near the bottom; preserve conversation-list scroll on refresh and reset for searches.
- Tasks: differentiate source mutation review from read-only review; correct proposal text to reflect explicit single-existing-text-file Apply.
- Knowledge: preserve content scroll on refresh, reset when switching subpages.
- Agent: activate existing `ua-agent-compact` rules at narrow widths.
- Modules, Skills, MCP: bound fields/cards, wrap narrow action rows.
- Whole window: passive anchor overflow checks on page activation, plus manual diagnostics menu. Overview overlap check is retained.

## Passive layout audit
Use **Tools > Unity AI Workspace > Diagnostics > Audit Visible UI Layout** with the Workspace window already open. The command logs the active page and viewport dimensions to Unity Console.

This audit measures only the outer page and visible, non-scroll anchors. It deliberately **does not** assert glyph rendering, keyboard accessibility, precise text clipping, scroll content bounds, popup placement, or actual pointer actions. It does not simulate clicks or alter the project.

The command cannot be invoked through the current Unity Architect Connect bridge because its allowed-menu list is empty. Manually open each page and invoke it; inspect any `[Unity AI Workspace UI]` warnings.

## Manual acceptance matrix — not yet executed
For **each** of the eight pages, test widths 360 / 600 / 900 / 1200 / 1600 px and at least one short-height dock around 420 px:

| Page | Required test |
|---|---|
| Overview | KPI cards vs recent activity; no overlap or clipped status |
| Chat | Search, rename, context menu, change conversation, read old messages while new output arrives, model popup, Ctrl/Cmd+Enter |
| Tasks | Sidebar compact mode, history scroll, approval cards, context panel, resize while editing, composer and Send/Stop, long titles/receipts |
| Modules | List/detail columns, stacked narrow mode, Basic/Advanced tabs, long workflow fields, unsaved-draft cancellation and Save |
| Project Knowledge | Overview/Explorer/Understanding/Knowledge & Experience/Changes, Sync while scrolled, asset selection, search focus and long paths |
| Skills | Installed/Install, search, long IDs/descriptions, refresh, install actions, repository URL input, narrow wrapping |
| Agent | Provider chooser, Setup/Back, model/effort popup, scroll to bottom, Ready/Error/Busy states in narrow dock |
| MCP Connections | Remote method selection, Advanced foldout, client list, long endpoint and errors, Connect/Disconnect disabled states |

Across all pages, validate:
1. No toolbar, button, popup, text field, or toast visually intersects another interactive control.
2. No horizontal overflow except the intentionally scrollable top navigation; vertical scrolling remains inside its proper pane.
3. Label text and placeholder baselines are readable, including hover, active, disabled, focus, and long text.
4. Switching pages and resizing does not discard unsent Chat/Task drafts or reset intentional reading position.
5. A Module with unsaved edits must require a clear discard confirmation before leaving/replacing its draft.
6. No UI action can grant a Task permission outside the unchanged review/permission pipeline.
7. Editor domain reload and re-opening the Workspace preserve persistent state as specified by the existing stores.

## Verification levels
- **Source reviewed:** code inspected and changes applied through the Unity Architect Connect proposal flow.
- **Compilation:** current `unity_project_info` shows zero compile errors and passed; not proof of interaction correctness.
- **Measured layout:** the active-page diagnostic must be run in a real open EditorWindow at each requested width; not yet completed across all pages.
- **Visual/pointer QA:** needs user-side Editor access or screenshots and direct interaction; not yet completed.
- **Task/Provider runtime acceptance:** intentionally outside this UI-only scope.

Keep the scene `Assets/Game/Scenes/Application/Persistent.unity` dirty state untouched. Existing historical Console errors are not newly attributed to the UI changes. The selected external bridge runtime may report setup_failed even when read and write calls work; that is not a UI acceptance result.

## Remaining UI acceptance work
- Run the matrix above in a real EditorWindow; record pass/fail per page, size and interaction, including exact screenshot references and error logs.
- Repair only reproducible remaining visual issues and verify regressions for all eight pages.
- Consolidate redundant theme selectors only after comparing effective styles and verifying that no active page references are broken.
- Remove obsolete UI code only after a full asset-reference audit. No migrations or task-data deletions in this UI pass.

## 2026-11-01 end-to-end source and layout pass (later update)

The user reported off-center placeholder/help text in all form inputs and densely
stacked paragraphs in Agent and Skills. Read and updated the actual UITK style
and the page/component source files; changes were staged/applied through the
Editor Bridge with SHA conflict checks.

### Per-page source audit
| Page | Source audit and applied fixes | Interactive visual QA |
|---|---|---|
| Overview | Inspected KPI/activity cards; added measured paragraph spacing and text wrapping | PENDING |
| Chat | Inspected sidebar, composer, messages and model picker; distinguish multiline editor from single-line search; increase message spacing | PENDING |
| Tasks | Inspected continuous composer, creation form, recovery notes and review cards; fix multiline placeholder alignment and label-on-top note fields | PENDING |
| Modules | Reviewed responsive list/detail, Basic/Advanced form, unsaved draft confirmation, multiline field padding, actions | PENDING |
| Project Knowledge | Reviewed all five subpages and shared memory editor; stack labeled input rows and space multiline review/evidence content | PENDING |
| Skills | Inspected Installed/Install, installed Skill cards, source URL and action rows; increase title/description/card spacing | PENDING |
| Agent | Inspected provider chooser, setup/onboarding, model selection, statuses and long guidance paragraphs; give labels/card sections natural height and spacing | PENDING |
| MCP Connections | Inspected standalone settings, client access and remote adapters; stack labeled TextFields and Local port, wrap long guidance | PENDING |

### Verified by Bridge
- After the edits through 2026-11-01T10:01Z, Unity reported `compilationState=passed` and `compilationErrors=0`.
- No active compile errors were reported; previous October Console errors from unrelated gameplay tooling remain historical.
- The UI Inspector's former 0x0 input warnings on Connections may have included closed Foldout descendants. The diagnostic now excludes hidden ancestors. The absence of a new warning alone does not prove every input is visible.
- The project scene was left unsaved/dirty as found. Agent/Task execution semantics were unchanged.

### Not proven
This bridge does **not** provide EditorWindow screenshots, synthetic pointer/keyboard
events, editor-menu invocation (`allowedMenus` currently empty), or a reliable
cross-page visual QA session. Therefore the request for full end-to-end
**visual** and **interaction** verification remains pending. Do not turn
source review or 0-error compilation into a runtime UX pass.

The acceptance matrix above should be executed with actual EditorWindow
interaction on all eight pages before calling this UI pass complete.


## 2026-11-01 Task history / scroll / placeholder pass

### User-reported behavior and source fixes
- **Scroll state:** Task history now retains its own offset when the list is refreshed,
  with a stale-callback guard. New searches and toggling Show archived reset this
  history scroll to the top. Task conversation preserves offset while reading and
  opens an unseen session at its latest activity. Details rail and inline context
  restore their offsets after UI Toolkit has measured layout.
- **Chat:** both conversation list and messages use revision guards for deferred
  scroll restoration. Messages follow the end only when the reader was near the
  end or changed conversations; reading older messages should retain position.
- **Skills and Modules:** retain scroll offsets for updates and button actions,
  but reset the detail pane when switching template/tab; Skills resets on
  Installed/Install tab changes.
- **Project Knowledge:** restores scroll after a render pass; switching subtab
  resets scroll intentionally, while refreshing the same view preserves it.
- **MCP Connections:** keep page scroll after status/action-driven rerenders.
- **Task history UX:** Chat-like list cards for title, state/time, selected
  row and context menu, right-click support, and inline rename persisted
  via the existing revision-checked Task Store. Archive/Restore remains.
  Permanent deletion was not introduced.
- **Input hints:** use the Unity 6000.3 official
  `TextField.textEdition.hidePlaceholderOnFocus` API (set uniformly by
  `WorkspaceTypography.ApplyTree`), with actual placeholder USS selectors
  for multiline/top versus single-line/middle alignment. No fake label or
  destructive value manipulation.

### Reproduction/acceptance checks requiring actual EditorWindow
1. Chat and Tasks: scroll up through an active conversation and cause a status
   update; view should not jump to the bottom. Switch Task, then return:
   previous scroll position should be remembered when mounted.
2. Tasks and Chat history: scroll midway and open/rename another item;
   history list should not jump. Right-click menu remains usable.
3. Modules: scroll detail to a lower workflow step, move it, save or preview;
   same relative scroll position should remain. Switch Basic/Advanced:
   reset to top of the new tab.
4. Knowledge/Skills/Connections: scroll halfway then refresh data; scroll must
   remain near the prior position. Switching Knowledge/Skills subtab should
   intentionally reset to the beginning.
5. Every TextField: empty placeholder visible while idle, disappears on
   click/focus, typed value is visible, placeholder comes back if field is
   empty after losing focus. Test single-line search and multiline composer.
6. At narrow and wide window widths, check mouse-wheel behavior independently
   inside the sidebar, center thread, context/details and main page scrollers.
   No adjacent pane should scroll as a result of refreshing another pane.

### Evidence
All source changes above were staged and applied to project `game-architecture`
through the Unity Architect Connect bridge. Last current-turn Unity project info
reported compile passed and zero compilation errors. Console has no new C#
errors during this pass. The bridge has no UI click/wheel automation or screenshot
surface; a complete visual end-to-end result cannot be asserted without using
the Unity Editor itself.


## Conversation-first layout and large-list scrolling (2026-11-01)

The user reported that the Task/Chat reading surface was too small, the Work
request-type text was vertically offset, and long lists should behave like
Task history/Archived rather than expanding without their own scroll.

Applied UI-only changes:
- Tasks: main conversation takes priority. At content widths under 1080px,
  Task history is available through the Sessions button rather than consuming
  a permanent side column. Context is opt-in and a right rail is reserved for
  content widths at least 1500px. Title/actions share a compact header row.
- Tasks: long Workflow/Model/Effort explanations are shown with a help control,
  not as always-open composer text. Message input stays accessible while the
  conversation receives more vertical room. Task cards use a stronger heading
  and content hierarchy.
- Tasks: native DropdownField used for the Work/Question/Scope change selector
  was replaced by the same button-and-WorkspacePopupMenu pattern as the other
  selections. Request-kind persistence and Send/Queue/Scope change semantics
  remain unchanged.
- Chat: at content widths below 1050px the history becomes an explicit view,
  maximizing the message column. Message typography/spacing are clearer.
- Modules: search is outside its own scrolling template list and remains
  visible. Selected templates are highlighted, and list/detail scroll
  positions continue to be handled independently.
- Skills: more than six filtered installed Skills are displayed in a bounded
  independent ScrollView; search stays above it. Existing status/edit actions
  are retained.
- Knowledge Explorer: asset list is a bounded independent ScrollView next to
  the Inspector. Search stays outside it; selecting an asset retains list
  position, while changing search resets to the beginning.

Verification from Bridge: compiler passed, zero C# errors and no new Warning
or Error console entries after the UI updates. The external runtime reports
setup_failed, but edit/read calls succeeded. Scene dirtiness was untouched.

This is source/compile-level verification, not a visual or mouse-wheel acceptance
run. The bridge currently does not expose an EditorWindow screenshot/click/wheel
automation facility. Before declaring full visual QA complete, test Task
composer request kind menu and its disabled controls, width transitions
around 1050/1080/1500px, nested Skills/Knowledge list scrolling, and
Modules narrow side-list behavior in the actual Editor.
