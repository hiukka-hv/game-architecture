using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityAIWorkspace.Core.Tasking;

namespace UnityAIWorkspace.Editor
{
    // Continuous Task sessions and explicit approved execution controls.
    internal sealed class WorkspaceTaskSessionView
    {
        private readonly Action<string> navigate;
        private VisualElement root, layout, sidebar, center, header, body, composer, noticeHost, entries, detailsContent;
        private ScrollView conversation, contextRail, inlineContext, historyScroll;
        private TextField search, input;
        private Button requestType;
        private string requestKind = "Work";
        private Button sessionsButton, contextButton, queueButton, scopeButton;
        private Label count, pageTitle;
        private WorkspaceTaskSessionListing listing;
        private WorkspaceTaskSessionSnapshot selected;
        private string selectedId, mountedId, query = "", notice = "", stamp = "", executionStamp = "", expiredApprovalId;
        private string renameId, renameDraft;
        private bool creating, showArchived, sessionsOpen, contextOpen, contextMode, detailsDirty, timelineDirty;
        private bool showSelectionHelp;
        private float width = 1000;
        private double nextPoll;
        private int conversationVersion, detailsVersion, historyVersion;
        private readonly Dictionary<string, float> positions = new Dictionary<string, float>();
        private readonly Dictionary<string, int> visibleEvents = new Dictionary<string, int>();

        private string Key(string suffix) =>
            "UnityAIWorkspace." + WorkspaceProjectIdentity.ProjectId + ".Sessions." + suffix;

        internal WorkspaceTaskSessionView(Action<string> navigate)
        {
            this.navigate = navigate ?? throw new ArgumentNullException(nameof(navigate));
            selectedId = EditorPrefs.GetString(Key("Selected"), "");
        }

        internal VisualElement Build()
        {
            root = new VisualElement();
            root.AddToClassList("ua-session-page");
            var toolbar = WorkspaceTaskUi.Row();
            toolbar.AddToClassList("ua-session-toolbar");
            pageTitle = WorkspaceTaskUi.Text("Tasks", "ua-section-title"); toolbar.Add(pageTitle);
            count = WorkspaceTaskUi.Text("", "ua-subtle");
            toolbar.Add(count);
            sessionsButton = WorkspaceTaskUi.Button("Sessions", () => { sessionsOpen = !sessionsOpen; ApplyLayout(); });
            toolbar.Add(sessionsButton);
            toolbar.Add(WorkspaceTaskUi.Button("+ New Task", BeginNewTask, true));
            toolbar.Add(WorkspaceTaskUi.Button("Refresh", Refresh));
            root.Add(toolbar);

            layout = new VisualElement();
            layout.AddToClassList("ua-session-layout");
            sidebar = new VisualElement();
            sidebar.AddToClassList("ua-session-sidebar");
            center = new VisualElement();
            center.AddToClassList("ua-session-main");
            contextRail = WorkspaceTaskUi.Scroll();
            contextRail.AddToClassList("ua-session-context");
            layout.Add(sidebar); layout.Add(center); layout.Add(contextRail);
            root.Add(layout);
            BuildSidebar();
            root.RegisterCallback<GeometryChangedEvent>(_ => ApplyLayout());
            Refresh();
            return root;
        }

        internal void SetCompact(float availableWidth)
        {
            width = availableWidth;
            ApplyLayout();
        }

        private void ApplyLayout()
        {
            if (layout == null) return;
            // Prioritize the conversation at ordinary Editor dock widths.
            // History has a dedicated mode below 1080px, and the context rail
            // is opt-in only on genuinely wide windows.
            var narrow = width < 1080;
            var wide = width >= 1500;
            var listOnly = narrow && sessionsOpen;
            root.EnableInClassList("ua-session-compact-height",
                root.resolvedStyle.height > 0 && root.resolvedStyle.height < 440);
            pageTitle.style.display = DisplayStyle.Flex;
            count.style.display = width < 900 ? DisplayStyle.None : DisplayStyle.Flex;
            sidebar.style.display = !narrow || listOnly ? DisplayStyle.Flex : DisplayStyle.None;
            sidebar.style.width = narrow ? Length.Percent(100) : new Length(218);
            sidebar.style.flexGrow = narrow ? 1 : 0;
            center.style.display = listOnly ? DisplayStyle.None : DisplayStyle.Flex;
            contextRail.style.display = wide && contextOpen && !creating && selected != null ?
                DisplayStyle.Flex : DisplayStyle.None;
            sessionsButton.style.display = narrow ? DisplayStyle.Flex : DisplayStyle.None;
            sessionsButton.text = sessionsOpen ? "Back to Task" : "Sessions";
            if (conversation != null)
                conversation.style.display = !wide && contextMode ? DisplayStyle.None : DisplayStyle.Flex;
            if (inlineContext != null)
                inlineContext.style.display = !wide && contextMode ? DisplayStyle.Flex : DisplayStyle.None;
            if (detailsContent != null)
            {
                var target = wide ? contextRail : inlineContext;
                if (target != null && detailsContent.parent != target)
                {
                    detailsContent.RemoveFromHierarchy();
                    target.Add(detailsContent);
                }
            }
            if (contextButton != null)
                contextButton.text = wide ? (contextOpen ? "Hide context" : "Context") :
                    contextMode ? "Conversation" : "Context";
            if (input != null)
                input.style.height = root.resolvedStyle.height > 0 && root.resolvedStyle.height < 540 ? 60 : 72;
        }

        internal void Tick()
        {
            if (root == null || root.panel == null || EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            try
            {
                if (WorkspaceTaskSessionService.ChangeStamp() != stamp ||
                    executionStamp != ExecutionStamp())
                    Refresh();
                else
                {
                    var review = selected == null ? null : WorkspaceTaskSessionRunner.LatestReview(selected);
                    DateTime expiry;
                    if (review != null && review.Decision == "pending" && review.Id != expiredApprovalId &&
                        (!DateTime.TryParse(review.ExpiresUtc, null,
                            System.Globalization.DateTimeStyles.RoundtripKind, out expiry) || expiry <= DateTime.UtcNow))
                        Refresh();
                    if (detailsDirty && !Editing(contextRail) && !Editing(inlineContext)) DrawDetails();
                    if (timelineDirty && !Editing(conversation)) DrawConversation();
                }
            }
            catch (Exception ex) { notice = "Session storage unavailable: " + ex.Message; DrawNotice(); }
        }

        private static string ExecutionStamp() =>
            WorkspaceTaskSessionRunner.Status + "|" + WorkspaceTaskSessionRunner.Busy + "|" +
            WorkspaceAgentProviderHost.Active.ProviderId + "|" + WorkspaceAgentProviderHost.Active.Status;

        private static bool Editing(VisualElement container)
        {
            var element = container?.panel?.focusController?.focusedElement as VisualElement;
            return element != null && container.Contains(element) &&
                (element is TextField || element.GetFirstAncestorOfType<TextField>() != null);
        }

        internal void SelectTask(string taskId)
        {
            if (string.IsNullOrWhiteSpace(taskId)) return;
            RememberScroll();
            selectedId = taskId; creating = false; sessionsOpen = false; contextMode = false;
            notice = "";
            EditorPrefs.SetString(Key("Selected"), taskId);
            Refresh();
        }

        internal void BeginNewTask()
        {
            RememberScroll();
            creating = true; sessionsOpen = false; mountedId = null;
            WorkspaceTaskDraftSettings.PreferredModuleId = "";
            WorkspaceTaskDraftSettings.Workflow = "auto";
            notice = "";
            Refresh();
        }

        internal void Refresh()
        {
            if (root == null) return;
            try
            {
                RememberScroll();
                listing = WorkspaceTaskSessionService.List();
                stamp = WorkspaceTaskSessionService.ChangeStamp();
                executionStamp = ExecutionStamp();
                if (!creating && !listing.Sessions.Any(x => x.TaskId == selectedId))
                    selectedId = listing.Sessions.FirstOrDefault(x => !x.Archived)?.TaskId;
                selected = listing.Sessions.FirstOrDefault(x => x.TaskId == selectedId);
                count.text = listing.Sessions.Count + " sessions";
                // Keep the inline rename TextField mounted while it has focus.
                // Incoming runner/status updates must not eat keyboard input.
                if (string.IsNullOrEmpty(renameId) || !Editing(sidebar))
                    DrawEntries();
                if (creating)
                {
                    if (mountedId != "new") MountNewTask();
                }
                else if (selected == null) MountEmpty();
                else
                {
                    var key = selected.TaskId + "|" + selected.Archived;
                    if (mountedId != key) MountSession();
                    DrawHeader();
                    DrawNotice();
                    if (!Editing(conversation)) DrawConversation(); else timelineDirty = true;
                    if (!Editing(contextRail) && !Editing(inlineContext)) DrawDetails(); else detailsDirty = true;
                    UpdateComposer();
                }
                ApplyLayout();
            }
            catch (Exception ex)
            {
                notice = "Cannot load Task sessions: " + ex.Message + ". Saved files were preserved.";
                if (noticeHost != null) DrawNotice();
                else { center.Clear(); center.Add(WorkspaceTaskUi.Text(notice, "ua-amber")); }
            }
            WorkspaceTypography.ApplyTree(root);
        }

        private void BuildSidebar()
        {
            sidebar.Add(WorkspaceTaskUi.Text("TASK SESSIONS", "ua-rail-heading"));
            search = new TextField { value = query };
            search.AddToClassList("ua-session-search");
            search.textEdition.placeholder = "Search title, goal or ID...";
            search.RegisterValueChangedCallback(e => { query = e.newValue ?? ""; DrawEntries(true); });
            sidebar.Add(search);
            var archived = new Toggle("Show archived") { value = showArchived };
            archived.RegisterValueChangedCallback(e => { showArchived = e.newValue; DrawEntries(true); });
            sidebar.Add(archived);
            historyScroll = WorkspaceTaskUi.Scroll();
            historyScroll.AddToClassList("ua-task-history-scroll");
            entries = new VisualElement();
            entries.AddToClassList("ua-session-entries");
            entries.AddToClassList("ua-task-history-entries");
            historyScroll.Add(entries);
            sidebar.Add(historyScroll);
            sidebar.Add(WorkspaceTaskUi.Text(
                "Select a Task · Right-click or use ⋯ for options", "ua-chat-sidebar-hint"));
        }

        private void DrawEntries(bool resetScroll = false)
        {
            if (listing == null || entries == null) return;
            var scroll = historyScroll;
            var restore = !resetScroll && scroll != null ? scroll.scrollOffset.y : 0f;
            entries.Clear();
            foreach (var warning in listing.Warnings)
                entries.Add(WorkspaceTaskUi.Text(warning, "ua-amber"));
            var sessions = listing.Sessions.Where(x => (showArchived || !x.Archived) &&
                (string.IsNullOrWhiteSpace(query) ||
                 ((x.Info.Title ?? "") + " " + (x.Info.Goal ?? "") + " " + x.TaskId)
                    .IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderByDescending(x => x.UpdatedUtc).ToArray();
            foreach (var session in sessions)
            {
                // Use Chat's compact conversation-card anatomy without touching
                // Task storage, permission flow, or the session menu actions.
                var item = new VisualElement();
                item.AddToClassList("ua-chat-sidebar-item");
                item.AddToClassList("ua-task-history-item");
                if (session.TaskId == selectedId && !creating)
                    item.AddToClassList("ua-chat-sidebar-item-active");
                if (renameId == session.TaskId)
                {
                    var editor = new TextField { value = renameDraft ?? session.Info.Title };
                    editor.AddToClassList("ua-chat-rename-field");
                    editor.textEdition.hidePlaceholderOnFocus = true;
                    editor.RegisterValueChangedCallback(e => renameDraft = e.newValue ?? "");
                    editor.RegisterCallback<KeyDownEvent>(e =>
                    {
                        if (e.keyCode == KeyCode.Return)
                        {
                            SaveRename(session.TaskId);
                            e.StopPropagation();
                        }
                        else if (e.keyCode == KeyCode.Escape)
                        {
                            renameId = null;
                            DrawEntries();
                            e.StopPropagation();
                        }
                    });
                    item.Add(editor);
                    var actions = new VisualElement();
                    actions.AddToClassList("ua-chat-inline-actions");
                    actions.Add(WorkspaceTaskUi.Button("Save", () => SaveRename(session.TaskId), true));
                    actions.Add(WorkspaceTaskUi.Button("Cancel", () =>
                    {
                        renameId = null;
                        DrawEntries();
                    }));
                    item.Add(actions);
                    editor.schedule.Execute(editor.Focus).ExecuteLater(60);
                    entries.Add(item);
                    continue;
                }
                var row = new VisualElement();
                row.AddToClassList("ua-chat-sidebar-row");
                var open = WorkspaceTaskUi.Button("", () => SelectTask(session.TaskId));
                open.AddToClassList("ua-chat-sidebar-open");
                open.tooltip = session.Info.Title;
                var title = WorkspaceTaskUi.Text(
                    string.IsNullOrWhiteSpace(session.Info.Title) ? "Untitled Task" :
                        session.Info.Title, "ua-chat-sidebar-title");
                title.pickingMode = PickingMode.Ignore;
                open.Add(title);
                var state = WorkspaceTaskUi.Text(
                    State(session) + " · " + WorkspaceTaskUi.Time(session.UpdatedUtc),
                    "ua-chat-sidebar-status");
                state.pickingMode = PickingMode.Ignore;
                open.Add(state);
                row.Add(open);
                Button menu = null;
                menu = WorkspaceTaskUi.Button("⋯", () => ShowSessionMenu(session, menu));
                menu.AddToClassList("ua-chat-sidebar-menu");
                menu.tooltip = "Open details, archive or restore Task";
                row.Add(menu);
                item.Add(row);
                item.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 1) return;
                    ShowSessionMenu(session, item);
                    e.StopPropagation();
                });
                entries.Add(item);
            }
            if (sessions.Length == 0)
                entries.Add(WorkspaceTaskUi.Text(
                    "No matching Tasks. Start a new Task.", "ua-chat-sidebar-hint"));
            WorkspaceTypography.ApplyTree(entries);
            var version = ++historyVersion;
            if (scroll != null)
                scroll.schedule.Execute(() =>
                {
                    if (scroll == historyScroll && version == historyVersion &&
                        scroll.panel != null)
                        scroll.scrollOffset = new Vector2(0f,
                            Mathf.Min(restore, scroll.verticalScroller.highValue));
                }).ExecuteLater(32);
        }

        private void ShowSessionMenu(WorkspaceTaskSessionSnapshot session, VisualElement anchor)
        {
            var items = new List<WorkspaceMenuItem>
            {
                WorkspaceMenuItem.Title(session.Info.Title),
                WorkspaceMenuItem.Option("Open session", () => SelectTask(session.TaskId)),
                WorkspaceMenuItem.Option("Rename", () => BeginRename(session.TaskId),
                    enabled: !session.HasRunningTurn),
                WorkspaceMenuItem.Option("Session details", () =>
                {
                    SelectTask(session.TaskId); contextOpen = true; contextMode = true;
                    SessionState.SetBool(Key(session.TaskId + ".details.session"), true);
                    DrawDetails(); ApplyLayout();
                }),
                WorkspaceMenuItem.Option(session.Archived ? "Restore" : "Archive", () => Change(() =>
                {
                    var latest = WorkspaceTaskSessionService.Read(session.TaskId);
                    return WorkspaceTaskSessionService.Store.SetArchived(latest.ProjectId, latest.TaskId,
                        latest.Revision, !latest.Archived);
                }), enabled: !session.HasRunningTurn)
            };
            WorkspacePopupMenu.Show(anchor ?? sidebar, items, 260f);
        }

        private void BeginRename(string taskId)
        {
            try
            {
                var task = WorkspaceTaskSessionService.Read(taskId);
                if (task.HasRunningTurn) return;
                renameId = taskId;
                renameDraft = task.Info.Title;
                DrawEntries();
            }
            catch (Exception ex)
            {
                notice = "Cannot rename Task: " + ex.Message;
                DrawNotice();
            }
        }

        private void SaveRename(string taskId)
        {
            try
            {
                var title = (renameDraft ?? "").Trim();
                if (title.Length == 0 || title.Length > 160)
                    throw new ArgumentException("Task title must contain 1–160 characters.");
                var task = WorkspaceTaskSessionService.Read(taskId);
                if (task.HasRunningTurn)
                    throw new InvalidOperationException("Rename is unavailable while the Task is running.");
                WorkspaceTaskSessionService.Store.Rename(
                    task.ProjectId, task.TaskId, task.Revision, title);
                renameId = null;
                renameDraft = null;
                Refresh();
            }
            catch (Exception ex)
            {
                notice = "Cannot rename Task: " + ex.Message;
                DrawNotice();
            }
        }

        private void MountNewTask()
        {
            center.Clear(); contextRail.Clear(); detailsContent = null;
            selected = null; composer = null; conversation = null; inlineContext = null;
            input = null; noticeHost = null; contextButton = null;
            var scroll = WorkspaceTaskUi.Scroll();
            scroll.Add(WorkspaceTaskUi.Text("What would you like to work on?", "ua-section-title"));
            scroll.Add(WorkspaceTaskUi.Text("Ask about the project, make changes, or test the game. " +
                "Send starts read-only work unless the Workflow requires plan review.", "ua-subtle"));
            var draft = new TextField { multiline = true,
                value = SessionState.GetString(Key("NewGoal"), "") };
            draft.AddToClassList("ua-session-input");
            draft.AddToClassList("ua-workspace-input-multiline");
            draft.textEdition.placeholder = "Describe what you want the agent to do…";
            draft.RegisterValueChangedCallback(e => SessionState.SetString(Key("NewGoal"), e.newValue ?? ""));
            scroll.Add(draft);
            scroll.Add(BuildSelectionControls());
            scroll.Add(WorkspaceTaskUi.Button("Send", Create, true));
            if (!string.IsNullOrEmpty(notice))
            {
                scroll.Add(WorkspaceTaskUi.Text(notice, "ua-amber"));
            }
            center.Add(scroll); mountedId = "new";
        }

        private void MountEmpty()
        {
            center.Clear(); contextRail.Clear(); detailsContent = null;
            composer = null; conversation = null; inlineContext = null; input = null;
            noticeHost = null; contextButton = null; mountedId = null;
            center.Add(WorkspaceTaskUi.Text("Start a continuous Task", "ua-section-title"));
            center.Add(WorkspaceTaskUi.Text("Describe a goal, then add requests as the work develops. A Module is optional.", "ua-subtle"));
            center.Add(WorkspaceTaskUi.Button("+ New Task", BeginNewTask, true));
        }

        private void MountSession()
        {
            center.Clear(); contextRail.Clear(); detailsContent = null;
            mountedId = selected.TaskId + "|" + selected.Archived;
            header = new VisualElement(); header.AddToClassList("ua-session-header"); center.Add(header);
            noticeHost = new VisualElement(); center.Add(noticeHost);
            body = new VisualElement(); body.AddToClassList("ua-session-body");
            conversation = WorkspaceTaskUi.Scroll(); inlineContext = WorkspaceTaskUi.Scroll();
            body.Add(conversation); body.Add(inlineContext); center.Add(body);
            composer = new VisualElement(); composer.AddToClassList("ua-session-composer"); center.Add(composer);
            MountComposer();
        }

        private void DrawHeader()
        {
            header.Clear();
            var heading = WorkspaceTaskUi.Row();
            heading.AddToClassList("ua-session-header-main");
            var title = WorkspaceTaskUi.Text(selected.Info.Title, "ua-session-title");
            title.style.flexGrow = 1; title.style.flexShrink = 1; title.tooltip = selected.Info.Title; heading.Add(title);
            heading.Add(WorkspaceTaskUi.Text(State(selected), "ua-session-state"));
            var turn = selected.Turns.FirstOrDefault(x => x.State == WorkspaceSessionTurnState.Running);
            var stopping = WorkspaceTaskSessionRunner.Owns(selected.TaskId) && turn != null && selected.StopRequested(turn.Id);
            var availability = WorkspaceTaskSessionRunner.Availability(selected);
            var hasPendingReview = !WorkspaceTaskSessionRunner.CanPrepareNewReview(selected);
            var statusText = WorkspaceTaskUi.Text(stopping ? "Stop requested · host Tools paused · waiting for Provider outcome" :
                WorkspaceTaskSessionRunner.Owns(selected.TaskId) ? WorkspaceTaskSessionRunner.Status :
                hasPendingReview ? "A plan is awaiting a decision below. Approve or Decline before planning again." :
                availability.Length > 0 ? availability : "Review queued requests to continue.", "ua-subtle");
            statusText.AddToClassList("ua-session-header-status");
            var actions = WorkspaceTaskUi.Row();
            actions.AddToClassList("ua-session-header-actions");
            if (!selected.Archived)
            {
                if (WorkspaceTaskSessionRunner.Owns(selected.TaskId))
                {
                    var stop = WorkspaceTaskUi.Button(stopping ? "Stop requested" : "Request stop", () =>
                    {
                        try { WorkspaceTaskSessionRunner.RequestStop(selected.TaskId); notice = ""; }
                        catch (Exception ex) { notice = ex.Message; }
                        Refresh();
                    });
                    stop.SetEnabled(!stopping); actions.Add(stop);
                }
                else
                {
                    var review = WorkspaceTaskUi.Button("Continue queued requests", async () =>
                    {
                        try { notice = await WorkspaceTaskSessionRunner.ProcessSentRequestAsync(selected.TaskId); }
                        catch (Exception ex) { notice = ex.Message; }
                        Refresh();
                    }, true);
                    review.tooltip = WorkspaceAgentProviderHost.Active is IWorkspaceAgentToolSession
                        ? "Prepare current project context and review the available observation Tools."
                        : "This Provider answers from supplied context; Workspace Tool execution is unavailable.";
                    review.SetEnabled(availability.Length == 0 && !hasPendingReview);
                    actions.Add(review);
                }
            }
            contextButton = WorkspaceTaskUi.Button("Context", () =>
            {
                if (width >= 1500) contextOpen = !contextOpen; else contextMode = !contextMode;
                ApplyLayout();
            });
            actions.Add(contextButton);
            var more = WorkspaceTaskUi.Button("⋯", () => ShowTaskActions());
            more.tooltip = "Task actions: recorded progress, Module methods, archive and Agent settings";
            actions.Add(more);
            heading.Add(actions);
            header.Add(heading);
            header.Add(statusText);
        }

        private void ShowTaskActions()
        {
            var session = selected;
            var items = new List<WorkspaceMenuItem>
            {
                WorkspaceMenuItem.Title("TASK ACTIONS"),
                WorkspaceMenuItem.Option("Recorded progress", () => Change(() =>
                    WorkspaceTaskSessionService.RecordProgress(session.TaskId)), enabled: !session.Archived),
                WorkspaceMenuItem.Option("Add Module method for future turns", () => ShowModuleMenu(session),
                    enabled: !session.Archived),
                WorkspaceMenuItem.Option(session.Archived ? "Restore" : "Archive", () => Change(() =>
                {
                    var latest = WorkspaceTaskSessionService.Read(session.TaskId);
                    return WorkspaceTaskSessionService.Store.SetArchived(latest.ProjectId, latest.TaskId,
                        latest.Revision, !latest.Archived);
                }), enabled: !session.HasRunningTurn),
                WorkspaceMenuItem.Option("Agent settings", () => navigate("agent"))
            };
            WorkspacePopupMenu.Show(header, items, 290f);
        }

        private void DrawNotice()
        {
            if (noticeHost == null) return;
            noticeHost.Clear();
            if (!string.IsNullOrWhiteSpace(notice))
            {
                var indicator = WorkspaceTaskUi.Text(notice.Length > 160 ?
                    notice.Substring(0, 160) + "… (full notice in conversation)" : notice, "ua-amber");
                indicator.tooltip = notice;
                noticeHost.Add(indicator);
            }
        }

        private void DrawConversation()
        {
            if (conversation == null || selected == null) return;
            var scrollKey = selected.TaskId + ".conversation";
            var hasPosition = positions.TryGetValue(scrollKey, out var saved);
            var offset = hasPosition ? saved : 0f;
            conversation.Clear();
            if (!string.IsNullOrWhiteSpace(notice))
            {
                var notification = WorkspaceTaskUi.Card("Task notice");
                WorkspaceTaskUi.Body(notification, Key(selected.TaskId + ".notice"), "Full notice", notice);
                conversation.Add(notification);
            }
            DrawApprovals(conversation);
            DrawQueue(conversation);
            var visible = visibleEvents.TryGetValue(selected.TaskId, out var value) ? value : 80;
            WorkspaceTaskTimelineView.Draw(conversation, selected, Key(selected.TaskId + ".timeline"), visible, () =>
            {
                visibleEvents[selected.TaskId] = visible + 80; RememberScroll(); DrawConversation();
            });
            var jump = WorkspaceTaskUi.Button("Jump to latest", () =>
                conversation.verticalScroller.value = conversation.verticalScroller.highValue);
            conversation.Add(jump);
            var target = conversation;
            var version = ++conversationVersion;
            target.schedule.Execute(() =>
            {
                if (target == conversation && version == conversationVersion &&
                    target.panel != null)
                {
                    var y = hasPosition ?
                        Mathf.Min(offset, target.verticalScroller.highValue) :
                        target.verticalScroller.highValue;
                    target.scrollOffset = new Vector2(0f, y);
                }
            }).ExecuteLater(35);
            timelineDirty = false;
            WorkspaceTypography.ApplyTree(conversation);
        }

        private void DrawApprovals(VisualElement parent)
        {
            var session = selected;
            var latest = WorkspaceTaskSessionRunner.LatestReview(session);
            if (!session.Archived && latest != null && latest.Decision == "pending")
            {
                var card = WorkspaceTaskUi.Card((latest.MutationScope == null ?
                    "Review read-only Task plan · " : "Review text mutation · ") + latest.PlanRevision);
                DateTime expiry;
                var expired = !DateTime.TryParse(latest.ExpiresUtc, null,
                    System.Globalization.DateTimeStyles.RoundtripKind, out expiry) || expiry <= DateTime.UtcNow;
                expiredApprovalId = expired ? latest.Id : null;
                var current = session.Revision == latest.ContextRevision + 1 && !expired;
                card.Add(WorkspaceTaskUi.Text(current ? latest.InputMessageIds.Count +
                    " request(s) · " + latest.ToolIds.Count + " permitted Tool(s)" :
                    expired ? "Approval expired. Decline this review before preparing another." :
                    "Session changed. Decline this stale review before preparing a new plan.", current ? "ua-small" : "ua-amber"));
                if (latest.MutationScope == null)
                    card.Add(WorkspaceTaskUi.Text(
                        "This approval only permits a read-only Agent response and selected " +
                        "observation Tools. It does NOT permit C#/asset edits, Unity mutations " +
                        "or shell commands. Connected Agent != project execution readiness.",
                        "ua-amber"));
                WorkspaceTaskUi.Body(card, Key(session.TaskId + ".review." + latest.Id),
                    "Inspect exact plan and context", session.Plans.Single(x => x.Revision == latest.PlanRevision).Description);
                if (latest.MutationScope != null)
                {
                    var scope = latest.MutationScope;
                    card.Add(WorkspaceTaskUi.Text(
                        "Mutation preview (not executable by the read-only runner): " +
                        scope.ActionCount + " operation(s), adapter " + scope.AdapterId,
                        "ua-amber"));
                    card.Add(WorkspaceTaskUi.Text(
                        "Operations: " + string.Join(", ", scope.Operations) +
                        "\nAsset roots: " + string.Join(", ", scope.AssetRoots) +
                        "\nPreview SHA-256: " + scope.PreviewHash,
                        "ua-small"));
                    if (scope.Actions != null)
                    {
                        foreach (var action in scope.Actions)
                        {
                            card.Add(WorkspaceTaskUi.Text(
                                action.Operation + " · " + action.SourcePath +
                                (string.IsNullOrEmpty(action.DestinationPath) ? "" :
                                    " → " + action.DestinationPath) +
                                "\nTool: " + action.ToolId +
                                " · Adapter: " + action.AdapterId +
                                "\nExpected GUID: " + (action.ExpectedGuid ?? "(new)") +
                                " · Expected SHA: " + (action.ExpectedContentHash ?? "(new)") +
                                "\nProposed SHA: " + action.ProposedChangeHash,
                                "ua-small"));
                        }
                    }
                    // Snapshot only: backs up original bytes and .meta under
                    // UnityAIWorkspaceData, never writes or restores Assets.
                    var capture = WorkspaceTaskUi.Button(
                        "Capture/verify source backup (no Apply)", () =>
                    {
                        try
                        {
                            var live = WorkspaceTaskSessionService.Read(session.TaskId);
                            var liveApproval = live.Approvals.Single(x => x.Id == latest.Id);
                            if (liveApproval.Decision != "pending" ||
                                liveApproval.MutationScope == null)
                                throw new InvalidOperationException(
                                    "Mutation review is no longer pending.");
                            var plan = liveApproval.MutationScope.VerifiedPlan(
                                live.ProjectId, live.TaskId, liveApproval);
                            if (plan.Actions.Count != 1)
                                throw new InvalidOperationException(
                                    "Multi-action snapshots require a separate coordinator.");
                            var snapshot = WorkspaceMutationBackupStore.Prepare(
                                live, plan, plan.Actions[0]);
                            notice = "Immutable source snapshot verified for " +
                                snapshot.AssetPath + "\nPreview SHA-256: " + snapshot.PreviewHash +
                                "\nOriginal SHA-256: " + snapshot.SourceSha256 +
                                "\nOriginal .meta SHA-256: " + snapshot.MetaSha256 +
                                "\nBackup only. No Unity Assets were changed; no execution granted.";
                        }
                        catch (Exception error)
                        {
                            notice = "Backup not created: " + error.Message +
                                "\nNo Unity Assets were changed.";
                        }
                        Refresh();
                    });
                    capture.SetEnabled(current && scope.ActionCount == 1 &&
                        scope.Operations.All(x => x == "file.create" || x == "file.edit"));
                    card.Add(capture);
                    card.Add(WorkspaceTaskUi.Button("Audit commit prerequisites (read-only)", () =>
                    {
                        try
                        {
                            notice = WorkspaceMutationCommitReadiness.Describe(
                                session.TaskId, latest.Id);
                        }
                        catch (Exception error)
                        {
                            notice = "Commit readiness inspection unavailable: " + error.Message +
                                "\nNo Unity Assets were changed.";
                        }
                        Refresh();
                    }));
                    card.Add(WorkspaceTaskUi.Text(
                        "Apply replaces one reviewed existing text file. Capture its backup first; " +
                        "after import, verify the receipt before finishing the Task.",
                        "ua-amber"));
                }
                var actions = WorkspaceTaskUi.Row();
                var run = WorkspaceTaskUi.Button(
                    latest.MutationScope != null ? "Approve and apply text edit" :
                    latest.ToolIds.Count == 0 ? "Approve read-only reply" :
                    "Approve read-only observation",
                    () =>
                    {
                        if (latest.MutationScope == null)
                        {
                            RunApproved(session.TaskId, latest.Id);
                            return;
                        }
                        if (!EditorUtility.DisplayDialog("Apply reviewed text edit",
                            "Replace the exact reviewed file? Preview SHA-256: " +
                            latest.MutationScope.PreviewHash +
                            "\nThe original and .meta backup are retained. No automatic retry.",
                            "Apply reviewed edit", "Cancel"))
                        {
                            return;
                        }
                        try
                        {
                            WorkspaceNativeTextCommitAdapter.Apply(session.TaskId, latest.Id,
                                latest.MutationScope.PreviewHash);
                            notice = "Text edit applied. Wait for import, then verify its receipt.";
                        }
                        catch (Exception error)
                        {
                            notice = "Apply stopped: " + error.Message +
                                "\nInspect the receipt before continuing.";
                        }
                        Refresh();
                    }, true);
                run.SetEnabled(current && (latest.MutationScope == null
                    ? WorkspaceTaskSessionRunner.Availability(session).Length == 0
                    : latest.MutationScope.ActionCount == 1 &&
                        latest.MutationScope.Operations.All(x => x == "file.edit") &&
                        !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
                        !EditorApplication.isPlayingOrWillChangePlaymode));
                actions.Add(run);
                actions.Add(WorkspaceTaskUi.Button("Decline", () => Change(() =>
                {
                    WorkspaceTaskSessionRunner.Decline(WorkspaceTaskSessionService.Read(session.TaskId), latest.Id);
                    return WorkspaceTaskSessionService.Read(session.TaskId);
                })));
                card.Add(actions); parent.Add(card);
            }
            var proposedChanges = WorkspaceTextChangeProposalTool.List(session.TaskId);
            if (proposedChanges.Count > 0)
            {
                var proposalCard = WorkspaceTaskUi.Card(
                    "Text change proposals · " + proposedChanges.Count);
                proposalCard.Add(WorkspaceTaskUi.Text(
                    "Proposal only; the Agent has not edited Unity Assets. " +
                    "For an existing text file, prepare a separate mutation review, capture a " +
                    "backup and explicitly approve Apply. New file creation is not supported.",
                    "ua-amber"));
                foreach (var proposal in proposedChanges.Take(8))
                {
                    proposalCard.Add(WorkspaceTaskUi.Text(
                        proposal.Operation + " · " + proposal.Path +
                        "\nRationale: " + proposal.Rationale +
                        "\nBefore SHA-256: " + (proposal.ExpectedContentHash.Length == 0 ?
                            "(new file)" : proposal.ExpectedContentHash) +
                        "\nProposed SHA-256: " + proposal.ProposedChangeHash +
                        "\n" + proposal.Preview, "ua-small"));
                    var prepareReview = WorkspaceTaskUi.Button(
                        "Prepare separate mutation review (no Apply)", () => Change(() =>
                            WorkspaceMutationReviewPlanner.Prepare(session.TaskId, proposal.ActionId)));
                    var awaitingReview = session.Approvals.Any(x => x.Decision == "pending");
                    prepareReview.SetEnabled(!session.Archived && !session.RequiresReview &&
                        !session.HasRunningTurn && !session.HasUnresolvedMutations &&
                        session.PendingMessages.Count == 0 && !awaitingReview);
                    proposalCard.Add(prepareReview);
                    proposalCard.Add(WorkspaceTaskUi.Button(
                        "Validate proposal against current Assets (read-only)", () =>
                    {
                        try
                        {
                            var current = WorkspaceTaskSessionService.Read(session.TaskId);
                            notice = WorkspaceTextChangePreviewReview.Inspect(current, proposal);
                        }
                        catch (Exception ex)
                        {
                            notice = "Proposal preflight failed: " + ex.Message +
                                "\nNo Unity Assets were changed.";
                        }
                        Refresh();
                    }));
                }
                parent.Add(proposalCard);
            }
            if (session.MutationReceipts != null && session.MutationReceipts.Count > 0)
            {
                var unresolved = session.MutationReceipts.Count(x => x.NeedsReconciliation);
                var receiptCard = WorkspaceTaskUi.Card(
                    "Mutation receipts · " + session.MutationReceipts.Count);
                receiptCard.Add(WorkspaceTaskUi.Text(
                    unresolved > 0
                        ? unresolved + " mutation(s) need reconciliation. Never retry automatically."
                        : "No unresolved mutation receipts in this Task journal.",
                    unresolved > 0 ? "ua-amber" : "ua-subtle"));
                // Show unresolved receipts first even in a long-running Task.
                var visibleReceipts = session.MutationReceipts
                    .Where(x => x.NeedsReconciliation)
                    .Concat(session.MutationReceipts.Where(x => !x.NeedsReconciliation).Reverse())
                    .Take(8);
                foreach (var receipt in visibleReceipts)
                {
                    receiptCard.Add(WorkspaceTaskUi.Text(
                        receipt.Status + " · " + receipt.Operation + " · " +
                        receipt.SourcePath + (string.IsNullOrEmpty(receipt.DestinationPath)
                            ? "" : " → " + receipt.DestinationPath),
                        receipt.NeedsReconciliation ? "ua-amber" : "ua-small"));
                    if (receipt.Status == "applied" || receipt.Status == "verified")
                    {
                        receiptCard.Add(WorkspaceTaskUi.Button("Verify source and finish", () =>
                        {
                            try
                            {
                                if (receipt.Status == "applied")
                                {
                                    WorkspaceMutationTransactionCoordinator.VerifyApplied(
                                        session.TaskId, receipt.Id);
                                }
                                WorkspaceMutationTransactionCoordinator.FinishVerified(
                                    session.TaskId, receipt.Id);
                                notice = "Source verified and Task finished. Gameplay remains unverified.";
                            }
                            catch (Exception error)
                            {
                                notice = "Verification stopped: " + error.Message;
                            }
                            Refresh();
                        }));
                    }
                    if (receipt.Status == "reserved" || receipt.Status == "applied")
                    {
                        receiptCard.Add(WorkspaceTaskUi.Button(
                            "Mark outcome unknown (no retry)", () =>
                        {
                            if (!EditorUtility.DisplayDialog("Record uncertain mutation outcome",
                                "The change may or may not have reached Unity Assets. " +
                                "This will record UNKNOWN, never retry or restore the asset. Continue?",
                                "Mark unknown", "Cancel"))
                                return;
                            try
                            {
                                WorkspaceMutationTransactionCoordinator.MarkUnknown(
                                    session.TaskId, receipt.Id,
                                    "Developer explicitly marked the incomplete operation uncertain.");
                                notice = "Receipt marked unknown. Inspect live source and backup " +
                                    "before manually acknowledging the outcome.";
                            }
                            catch (Exception error)
                            {
                                notice = "Cannot mark outcome unknown: " + error.Message;
                            }
                            Refresh();
                        }));
                    }
                    if (receipt.Status == "unknown" && !session.Archived)
                    {
                        var noteKey = Key(session.TaskId + ".MutationReview." + receipt.Id);
                        var note = new TextField("Manual reconciliation note")
                        {
                            multiline = true,
                            value = SessionState.GetString(noteKey, "")
                        };
                        note.AddToClassList("ua-labeled-input");
                        note.AddToClassList("ua-workspace-input-multiline");
                        note.RegisterValueChangedCallback(e =>
                            SessionState.SetString(noteKey, e.newValue ?? ""));
                        receiptCard.Add(note);
                        receiptCard.Add(WorkspaceTaskUi.Text(
                            "Manual close-out records uncertainty, abandons the transaction Turn " +
                            "and blocks its WorkItem; it does not verify success, restore or retry. " +
                            "Inspect the asset and provide a specific note (at least 24 characters).",
                            "ua-amber"));
                        receiptCard.Add(WorkspaceTaskUi.Button(
                            "Acknowledge uncertainty after manual review", () =>
                        {
                            if (!EditorUtility.DisplayDialog("Acknowledge unresolved transaction",
                                "Only continue after inspecting the current asset and backup. " +
                                "The outcome will remain UNVERIFIED. The transaction Turn " +
                                "will be ABANDONED, its WorkItem BLOCKED and the receipt acknowledged. " +
                                "No file will be restored or retried. Proceed?",
                                "Acknowledge unverified", "Cancel"))
                                return;
                            try
                            {
                                notice = WorkspaceMutationManualReconciliation.Acknowledge(
                                    session.TaskId, receipt.Id, note.value);
                                SessionState.EraseString(noteKey);
                            }
                            catch (Exception error)
                            {
                                notice = "Manual reconciliation refused: " + error.Message;
                            }
                            Refresh();
                        }));
                    }
                }
                if (unresolved > 0)
                {
                    receiptCard.Add(WorkspaceTaskUi.Button("Inspect current asset state (read-only)", () =>
                    {
                        try
                        {
                            var current = WorkspaceTaskSessionService.Read(session.TaskId);
                            var observations = WorkspaceMutationReadback.Inspect(current);
                            notice = "READ-ONLY MUTATION RECONCILIATION\n" +
                                string.Join("\n", observations.Select(x =>
                                    x.Result + " · " + x.Operation + " · " +
                                    x.AssetPath + ": " + x.Detail).ToArray()) +
                                "\nNo changes made. Matching bytes/GUIDs do not automatically verify an action.";
                        }
                        catch (Exception error)
                        {
                            notice = "Read-only reconciliation unavailable: " + error.Message;
                        }
                        Refresh();
                    }));
                }
                receiptCard.Add(WorkspaceTaskUi.Text(
                    "Saved receipts record intent and results, not gameplay correctness. " +
                    "Readback observations require separate verification before closing an unknown outcome.",
                    "ua-subtle"));
                parent.Add(receiptCard);
            }
            if (!session.Archived && session.RequiresReview && !WorkspaceTaskSessionRunner.Busy)
            {
                var card = WorkspaceTaskUi.Card("Recovery review required");
                card.Add(WorkspaceTaskUi.Text(WorkspaceTaskContinuityInspector.Describe(session),
                    "ua-subtle"));
                card.Add(WorkspaceTaskUi.Button("Open Agent connection", () => navigate("agent")));
                var key = Key(session.TaskId + ".RecoveryNote");
                var note = new TextField("Review note") { value = SessionState.GetString(key, ""), multiline = true };
                note.AddToClassList("ua-labeled-input");
                note.AddToClassList("ua-workspace-input-multiline");
                note.RegisterValueChangedCallback(e => SessionState.SetString(key, e.newValue ?? "")); card.Add(note);
                var close = WorkspaceTaskUi.Button("Close tracking · outcome unverified", () => Change(() =>
                {
                    WorkspaceTaskSessionRunner.AbandonForContinuation(
                        WorkspaceTaskSessionService.Read(session.TaskId), note.value);
                    return WorkspaceTaskSessionService.Read(session.TaskId);
                }));
                close.SetEnabled(!session.HasUnresolvedMutations &&
                    !WorkspaceAgentTurnRunner.Busy);
                card.Add(close);
                parent.Add(card);
            }
        }

        private void DrawQueue(VisualElement parent)
        {
            var session = selected;
            var queue = WorkspaceTaskUi.Fold(Key(session.TaskId + ".queue"),
                "Queued requests (" + session.PendingMessages.Count + ")");
            queue.Add(WorkspaceTaskUi.Text("These requests require a reviewed next plan. Withdrawing preserves history.", "ua-subtle"));
            foreach (var message in session.PendingMessages.Take(50))
            {
                queue.Add(WorkspaceTaskUi.Text((message.RequestKind ?? "work") +
                    (message.Selection == null ? " · Legacy defaults" : " · " + message.Selection.Workflow +
                        " · " + (string.IsNullOrEmpty(message.Selection.Model) ? "Provider default" : message.Selection.Model) +
                        " · " + message.Selection.Effort) + " · " +
                    message.Text.Substring(0, Math.Min(160, message.Text.Length))));
                if (!session.Archived) queue.Add(WorkspaceTaskUi.Button("Withdraw request", () => Change(() =>
                    WorkspaceTaskSessionService.WithdrawRequest(session.TaskId, message.Id))));
            }
            if (session.PendingMessages.Count > 50) queue.Add(WorkspaceTaskUi.Text("Showing the first 50 requests.", "ua-subtle"));
            parent.Add(queue);
        }

        private void DrawDetails()
        {
            if (selected == null || inlineContext == null) return;
            var railOffset = contextRail.scrollOffset;
            var inlineOffset = inlineContext.scrollOffset;
            contextRail.Clear(); inlineContext.Clear();
            // A single mounted details tree moves between the rail and inline context view.
            var content = new VisualElement();
            detailsContent = content;
            content.AddToClassList("ua-session-details");
            WorkspaceTaskDetailsView.Draw(content, selected, Key(selected.TaskId + ".details"), navigate, Change);
            if (width >= 1500) contextRail.Add(content); else inlineContext.Add(content);
            var inline = inlineContext;
            var version = ++detailsVersion;
            contextRail.schedule.Execute(() =>
            {
                if (version == detailsVersion && contextRail.panel != null)
                    contextRail.scrollOffset = new Vector2(railOffset.x,
                        Mathf.Min(railOffset.y, contextRail.verticalScroller.highValue));
            }).ExecuteLater(35);
            inline.schedule.Execute(() =>
            {
                if (inline == inlineContext && version == detailsVersion &&
                    inline.panel != null)
                    inline.scrollOffset = new Vector2(inlineOffset.x,
                        Mathf.Min(inlineOffset.y, inline.verticalScroller.highValue));
            }).ExecuteLater(35);
            detailsDirty = false;
            WorkspaceTypography.ApplyTree(content);
        }

        private void MountComposer()
        {
            composer.Clear();
            var session = selected;
            input = null; queueButton = null; scopeButton = null;
            if (session.Archived)
            {
                composer.Add(WorkspaceTaskUi.Text("Restore this Task to add another request.", "ua-subtle"));
                return;
            }
            var choices = new List<string> { "Work", "Question", "Scope change" };
            var modeKey = Key(session.TaskId + ".RequestKind");
            var remembered = SessionState.GetString(modeKey, "Work");
            requestKind = choices.Contains(remembered) ? remembered : "Work";
            requestType = WorkspaceTaskUi.Button(requestKind + " ▾", () =>
            {
                var items = new List<WorkspaceMenuItem> {
                    WorkspaceMenuItem.Title("REQUEST TYPE · NEXT MESSAGE")
                };
                foreach (var choice in choices)
                {
                    var selectedKind = choice;
                    items.Add(WorkspaceMenuItem.Option(selectedKind, () =>
                    {
                        requestKind = selectedKind;
                        SessionState.SetString(modeKey, requestKind);
                        requestType.text = requestKind + " ▾";
                        UpdateComposer();
                    }, requestKind == selectedKind));
                }
                WorkspacePopupMenu.Show(requestType, items, 230f);
            });
            requestType.AddToClassList("ua-session-request-type");
            input = new TextField { multiline = true, value = SessionState.GetString(Key(session.TaskId + ".Draft"), "") };
            input.AddToClassList("ua-session-input");
            input.AddToClassList("ua-workspace-input-multiline");
            input.textEdition.placeholder = "Add work, ask a question or change the scope...";
            input.RegisterValueChangedCallback(e =>
            {
                SessionState.SetString(Key(session.TaskId + ".Draft"), e.newValue ?? ""); UpdateComposer();
            });
            composer.Add(input);
            composer.Add(BuildSelectionControls());

            // Keep the request kind separate from the actions. The send button
            // is aligned to the trailing edge even when the hint above wraps.
            var footer = WorkspaceTaskUi.Row();
            footer.AddToClassList("ua-session-composer-footer");
            footer.Add(requestType);

            var actions = new VisualElement();
            actions.AddToClassList("ua-session-composer-actions");
            scopeButton = WorkspaceTaskUi.Button("Save & request stop", () => SaveRequest(true));
            scopeButton.AddToClassList("ua-session-composer-stop");
            queueButton = WorkspaceTaskUi.Button(
                session.HasRunningTurn ? "Queue" : "Send", () => SaveRequest(false), true);
            queueButton.AddToClassList("ua-session-composer-send");
            actions.Add(scopeButton);
            actions.Add(queueButton);
            footer.Add(actions);
            composer.Add(footer);
            input.RegisterCallback<KeyDownEvent>(e =>
            {
                if ((e.ctrlKey || e.commandKey) && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) &&
                    queueButton.enabledSelf)
                { SaveRequest(false); e.StopPropagation(); }
            });
            queueButton.tooltip = "Save to this Task's queue. Ctrl/Cmd+Enter; Enter adds a new line.";
            requestType.tooltip = "Questions queue during execution. Live steering is unavailable; scope changes may request stop.";
        }

        private void UpdateComposer()
        {
            if (input == null || selected == null) return;
            var length = (input.value ?? "").Trim().Length;
            var valid = length > 0 && length <= 16000 && !selected.Archived;
            queueButton.SetEnabled(valid);
            scopeButton.style.display = WorkspaceTaskSessionRunner.Owns(selected.TaskId) && requestKind == "Scope change" ?
                DisplayStyle.Flex : DisplayStyle.None;
            scopeButton.SetEnabled(valid && requestKind == "Scope change");
        }

        private async void SaveRequest(bool stop)
        {
            if (selected == null || input == null) return;
            try
            {
                var kind = requestKind == "Question" ? "question" :
                    requestKind == "Scope change" ? "scope-change" : "work";
                string taskId = selected.TaskId;
                WorkspaceTaskSessionRunner.QueueRequest(selected, input.value, kind, stop);
                input.SetValueWithoutNotify(""); SessionState.EraseString(Key(selected.TaskId + ".Draft"));
                notice = stop ? "Scope change saved. Stop requested; wait for Provider outcome." :
                    "Request saved. Preparing read-only work.";
                Refresh();
                if (!stop)
                {
                    notice = await WorkspaceTaskSessionRunner.ProcessSentRequestAsync(taskId);
                }
            }
            catch (Exception ex) { notice = ex.Message; }
            Refresh();
        }

        private void RememberScroll()
        {
            if (selected != null && conversation != null && conversation.panel != null &&
                conversation.resolvedStyle.display != DisplayStyle.None &&
                conversation.worldBound.height > 0f)
                positions[selected.TaskId + ".conversation"] = conversation.scrollOffset.y;
        }

        private void ShowModuleMenu(WorkspaceTaskSessionSnapshot session)
        {
            var items = new List<WorkspaceMenuItem> { WorkspaceMenuItem.Title("ADD METHOD · FUTURE TURNS") };
            foreach (var module in WorkspaceModuleTemplateStore.All().Where(x => x.enabled && !x.archived))
            {
                var id = module.id;
                items.Add(WorkspaceMenuItem.Option(module.name, () => Change(() =>
                    WorkspaceTaskSessionService.ApplyModule(WorkspaceTaskSessionService.Read(session.TaskId), id, session.Info.Goal))));
            }
            if (items.Count == 1) items.Add(WorkspaceMenuItem.Option("No enabled Modules", null, enabled: false));
            WorkspacePopupMenu.Show(header, items, 290f);
        }

        private VisualElement BuildSelectionControls()
        {
            var controls = new VisualElement();
            controls.AddToClassList("ua-session-selection-controls");
            var row = WorkspaceTaskUi.Row();
            row.AddToClassList("ua-session-selection-options");
            controls.Add(row);
            Button workflow = null;
            workflow = WorkspaceTaskUi.Button("Workflow: " + WorkspaceTaskDraftSettings.Workflow, () =>
            {
                var items = new List<WorkspaceMenuItem>
                {
                    WorkspaceMenuItem.Title("WORKFLOW · NEXT REQUEST"),
                    WorkspaceMenuItem.Option("Auto — continue previous method, otherwise General", () =>
                    {
                        WorkspaceTaskDraftSettings.Workflow = "auto";
                        workflow.text = "Workflow: Auto";
                    }),
                    WorkspaceMenuItem.Option("General", () =>
                    {
                        WorkspaceTaskDraftSettings.Workflow = "general";
                        workflow.text = "Workflow: General";
                    })
                };
                foreach (var module in WorkspaceModuleTemplateStore.All().Where(x => x.enabled && !x.archived))
                {
                    string id = module.id;
                    string title = module.name;
                    items.Add(WorkspaceMenuItem.Option(title, () =>
                    {
                        WorkspaceTaskDraftSettings.Workflow = "module";
                        WorkspaceTaskDraftSettings.PreferredModuleId = id;
                        workflow.text = "Workflow: " + title;
                    }));
                }
                WorkspacePopupMenu.Show(workflow, items, 320f);
            });
            if (WorkspaceTaskDraftSettings.Workflow == "module")
            {
                var module = WorkspaceModuleTemplateStore.Find(WorkspaceTaskDraftSettings.PreferredModuleId);
                workflow.text = "Workflow: " + (module?.name ?? "Missing — reselect");
            }
            row.Add(workflow);
            Button model = null;
            model = WorkspaceTaskUi.Button("Model: " +
                (WorkspaceTaskDraftSettings.CustomModel ? WorkspaceTaskDraftSettings.Model : "Inherit Agent"), () =>
            {
                var items = new List<WorkspaceMenuItem>
                {
                    WorkspaceMenuItem.Title("MODEL · NEXT REQUEST"),
                    WorkspaceMenuItem.Option("Inherit Agent", () =>
                    {
                        WorkspaceTaskDraftSettings.CustomModel = false;
                        WorkspaceTaskDraftSettings.CustomEffort = false;
                        model.text = "Model: Inherit Agent";
                        RefreshSelectionControls(controls);
                    })
                };
                var catalog = WorkspaceAgentProviderHost.Active as IWorkspaceAgentModelCatalog;
                foreach (string available in catalog?.AvailableModels ?? Array.Empty<string>())
                {
                    string value = available;
                    items.Add(WorkspaceMenuItem.Option(value, () =>
                    {
                        WorkspaceTaskDraftSettings.CustomModel = true;
                        WorkspaceTaskDraftSettings.Model = value;
                        WorkspaceTaskDraftSettings.CustomEffort = true;
                        WorkspaceTaskDraftSettings.Effort = "";
                        RefreshSelectionControls(controls);
                    }));
                }
                WorkspacePopupMenu.Show(model, items, 300f);
            });
            row.Add(model);
            Button effort = null;
            effort = WorkspaceTaskUi.Button("Effort: " +
                (WorkspaceTaskDraftSettings.CustomEffort
                    ? (string.IsNullOrEmpty(WorkspaceTaskDraftSettings.Effort) ? "Model default" : WorkspaceTaskDraftSettings.Effort)
                    : "Inherit Agent"), () =>
            {
                var items = new List<WorkspaceMenuItem>
                {
                    WorkspaceMenuItem.Title("EFFORT · NEXT REQUEST"),
                    WorkspaceMenuItem.Option("Inherit Agent", () =>
                    {
                        WorkspaceTaskDraftSettings.CustomEffort = false;
                        RefreshSelectionControls(controls);
                    }),
                    WorkspaceMenuItem.Option("Model default", () =>
                    {
                        WorkspaceTaskDraftSettings.CustomEffort = true;
                        WorkspaceTaskDraftSettings.Effort = "";
                        RefreshSelectionControls(controls);
                    })
                };
                var catalog = WorkspaceAgentProviderHost.Active as IWorkspaceAgentModelCatalog;
                foreach (string available in catalog?.EffortsFor(WorkspaceTaskDraftSettings.EffectiveModel) ?? Array.Empty<string>())
                {
                    string value = available;
                    items.Add(WorkspaceMenuItem.Option(value, () =>
                    {
                        WorkspaceTaskDraftSettings.CustomEffort = true;
                        WorkspaceTaskDraftSettings.Effort = value;
                        RefreshSelectionControls(controls);
                    }));
                }
                WorkspacePopupMenu.Show(effort, items, 280f);
            });
            row.Add(effort);
            const string hintText =
                "Choices apply when you send. Queued requests keep their saved choices. " +
                "Auto continues the previous workflow; automatic recommendations are not enabled.";
            var help = WorkspaceTaskUi.Button(showSelectionHelp ? "Hide help" : "?", () =>
            {
                showSelectionHelp = !showSelectionHelp;
                RefreshSelectionControls(controls);
            });
            help.AddToClassList("ua-session-selection-help-toggle");
            help.tooltip = hintText;
            row.Add(help);
            if (showSelectionHelp)
            {
                var guidance = WorkspaceTaskUi.Text(hintText, "ua-subtle");
                guidance.AddToClassList("ua-session-selection-hint");
                controls.Add(guidance);
            }
            return controls;
        }

        private void RefreshSelectionControls(VisualElement controls)
        {
            var parent = controls.parent;
            if (parent == null)
            {
                return;
            }
            int index = parent.IndexOf(controls);
            controls.RemoveFromHierarchy();
            parent.Insert(index, BuildSelectionControls());
        }

        private async void Create()
        {
            try
            {
                var session = WorkspaceTaskSessionService.Create(SessionState.GetString(Key("NewGoal"), ""),
                    WorkspaceTaskDraftSettings.Workflow == "module"
                        ? WorkspaceTaskDraftSettings.PreferredModuleId : null);
                SessionState.EraseString(Key("NewGoal")); creating = false; mountedId = null;
                SelectTask(session.TaskId);
                notice = await WorkspaceTaskSessionRunner.ProcessSentRequestAsync(session.TaskId);
                Refresh();
            }
            catch (Exception ex) { notice = ex.Message; mountedId = null; Refresh(); }
        }

        private void Change(Func<WorkspaceTaskSessionSnapshot> action)
        {
            try { action(); notice = ""; }
            catch (Exception ex) { notice = ex.Message; }
            Refresh();
        }

        private async void RunApproved(string taskId, string approvalId)
        {
            try
            {
                var running = WorkspaceTaskSessionRunner.ApproveAndRunAsync(taskId, approvalId);
                Refresh(); await running; notice = "";
            }
            catch (Exception ex) { notice = ex.Message; }
            Refresh();
        }

        private static string State(WorkspaceTaskSessionSnapshot session)
        {
            var turn = session.Turns.FirstOrDefault(x => x.State == WorkspaceSessionTurnState.Running);
            var lastCompleted = session.Events.LastOrDefault(x =>
                (x.Kind == WorkspaceSessionEventKind.TurnRecorded ||
                 x.Kind == WorkspaceSessionEventKind.TurnAbandoned) &&
                x.Turn != null && x.Turn.State == WorkspaceSessionTurnState.Completed)?.Turn;
            var lastWork = lastCompleted == null ? null :
                session.Approvals.Where(x => x.TurnId == lastCompleted.Id)
                    .SelectMany(x => session.Plans.Where(p => p.Revision == x.PlanRevision))
                    .SelectMany(p => p.WorkItemIds)
                    .Select(id => session.WorkItems.FirstOrDefault(w => w.Id == id))
                    .LastOrDefault(w => w != null);
            return session.Archived ? "Archived" :
                !WorkspaceTaskSessionRunner.Owns(session.TaskId) && session.RequiresReview ? "Review required" :
                turn != null && session.StopRequested(turn.Id) ? "Stop requested" :
                WorkspaceTaskSessionRunner.Owns(session.TaskId) ? "Agent working" :
                session.PendingMessages.Count > 0 ? "Requests waiting" :
                lastWork != null && lastWork.State == WorkspaceSessionWorkState.Answered ?
                    "Answered · unverified" : "Ready for next request";
        }
    }
}
