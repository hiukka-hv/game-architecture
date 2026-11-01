using System;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // A single clear conversation row; right-click or use the visible ... menu.
    // No legacy Test transcript, store or runtime is accessed here.
    internal sealed class WorkspaceChatSidebar
    {
        private readonly Action<string> selected;
        private readonly VisualElement root = new VisualElement();
        private readonly VisualElement entries = new VisualElement();
        private TextField search;
        private ScrollView listScroll;
        private string query = "", renameId, renameDraft;
        private int lastRevision = -1;
        private int renderVersion;

        internal WorkspaceChatSidebar(Action<string> onSelected)
        {
            selected = onSelected ?? throw new ArgumentNullException(nameof(onSelected));
        }

        internal VisualElement Build()
        {
            root.AddToClassList("ua-chat-sidebar");
            var top = new VisualElement();
            top.AddToClassList("ua-chat-sidebar-top");
            top.Add(WorkspaceTaskDashboard.StyledLabel("Conversations", "ua-section-title"));
            var create = WorkspaceTaskDashboard.ActionButton("+ New Chat", () =>
            {
                try
                {
                    WorkspaceChatController.NewConversation();
                    renameId = null;
                    selected(WorkspaceChatController.SelectedId);
                    Refresh(true);
                }
                catch (Exception ex) { EditorUtility.DisplayDialog("New Chat", ex.Message, "OK"); }
            }, true);
            create.tooltip = "Create an independent conversation";
            top.Add(create);
            search = new TextField
            {
                multiline = false,
                isDelayed = false,
                isReadOnly = false
            };
            search.AddToClassList("ua-task-search");
            search.AddToClassList("ua-chat-search");
            search.style.width = Length.Percent(100);
            search.style.minWidth = 0;
            search.style.flexShrink = 1;
            search.style.overflow = Overflow.Hidden;
            search.style.unityTextAlign = UnityEngine.TextAnchor.MiddleLeft;
            search.textEdition.placeholder = "Search chats or ID...";
            search.value = query;
            var input = search.Q<VisualElement>(className: TextField.inputUssClassName);
            if (input != null)
            {
                input.style.minWidth = 0;
                input.style.flexShrink = 1;
                input.style.overflow = Overflow.Hidden;
                input.style.unityTextAlign = UnityEngine.TextAnchor.MiddleLeft;
            }
            search.tooltip = "Search conversation names, IDs and messages";
            search.RegisterValueChangedCallback(e =>
            {
                query = e.newValue ?? "";
                if (listScroll != null) listScroll.scrollOffset = UnityEngine.Vector2.zero;
                Refresh(true);
            });
            top.Add(search);
            root.Add(top);

            var scroller = new ScrollView(ScrollViewMode.Vertical);
            listScroll = scroller;
            scroller.AddToClassList("ua-chat-sidebar-scroll");
            scroller.Add(entries);
            root.Add(scroller);
            root.Add(WorkspaceTaskDashboard.StyledLabel(
                "Click a chat to open · Right-click for options", "ua-chat-sidebar-hint"));
            WorkspaceTypography.ApplyTree(root);
            Refresh(true);
            return root;
        }

        internal void Refresh(bool force = false)
        {
            if (search == null) return;
            if (!force && lastRevision == WorkspaceChatController.Revision) return;
            var previousOffset = listScroll != null ? listScroll.scrollOffset.y : 0f;
            lastRevision = WorkspaceChatController.Revision;
            entries.Clear();
            var conversations = WorkspaceChatController.History.Items
                .Where(c => !c.archived && (
                    string.IsNullOrWhiteSpace(query) ||
                    (c.id ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (c.title ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    c.messages.Any(m => (m.body ?? "").IndexOf(
                        query, StringComparison.OrdinalIgnoreCase) >= 0)))
                .OrderByDescending(c => c.updatedUtc, StringComparer.Ordinal)
                .ToArray();
            foreach (var conversation in conversations)
            {
                var id = conversation.id;
                var item = new VisualElement();
                item.AddToClassList("ua-chat-sidebar-item");
                bool current = WorkspaceChatController.SelectedId == id;
                if (current) item.AddToClassList("ua-chat-sidebar-item-active");

                if (renameId == id)
                {
                    var editor = new TextField { value = renameDraft ?? conversation.title };
                    editor.AddToClassList("ua-chat-rename-field");
                    editor.RegisterValueChangedCallback(e => renameDraft = e.newValue);
                    editor.RegisterCallback<KeyDownEvent>(e =>
                    {
                        if (e.keyCode == UnityEngine.KeyCode.Return)
                        {
                            SaveRename(id);
                            e.StopPropagation();
                        }
                        else if (e.keyCode == UnityEngine.KeyCode.Escape)
                        {
                            renameId = null;
                            Refresh(true);
                        }
                    });
                    item.Add(editor);
                    var actions = new VisualElement();
                    actions.AddToClassList("ua-chat-inline-actions");
                    actions.Add(WorkspaceTaskDashboard.ActionButton("Save", () => SaveRename(id)));
                    actions.Add(WorkspaceTaskDashboard.ActionButton("Cancel", () =>
                    {
                        renameId = null;
                        Refresh(true);
                    }));
                    item.Add(actions);
                    editor.schedule.Execute(editor.Focus).ExecuteLater(60);
                }
                else
                {
                    var row = new VisualElement();
                    row.AddToClassList("ua-chat-sidebar-row");
                    var open = WorkspaceTaskDashboard.ActionButton("", () =>
                    {
                        if (WorkspaceChatController.Select(id))
                        {
                            selected(id);
                            Refresh(true);
                        }
                    });
                    open.AddToClassList("ua-chat-sidebar-open");
                    open.tooltip = "Open conversation: " + conversation.title;
                    var name = WorkspaceTaskDashboard.StyledLabel(
                        conversation.title ?? "Untitled Chat", "ua-chat-sidebar-title");
                    name.pickingMode = PickingMode.Ignore;
                    open.Add(name);
                    var (statusLabel, statusClass) = ConversationStatus(conversation);
                    var state = WorkspaceTaskDashboard.StyledLabel(
                        "Chat: " + statusLabel, "ua-chat-sidebar-status");
                    state.AddToClassList(statusClass);
                    state.pickingMode = PickingMode.Ignore;
                    open.Add(state);
                    row.Add(open);
                    Button menuButton = null;
                    menuButton = WorkspaceTaskDashboard.ActionButton("⋯",
                        () => ShowMenu(id, menuButton));
                    menuButton.AddToClassList("ua-chat-sidebar-menu");
                    menuButton.tooltip = "Rename, archive or delete this conversation";
                    row.Add(menuButton);
                    item.Add(row);
                }

                item.RegisterCallback<PointerDownEvent>(e =>
                {
                    if (e.button != 1) return;
                    WorkspacePopupMenu.Show(item, ConversationActions(id), 230f);
                    e.StopPropagation();
                    // StopPropagation alone handles this UI Toolkit event in Unity 6.3.
                });
                entries.Add(item);
            }
            if (conversations.Length == 0)
                entries.Add(WorkspaceTaskDashboard.StyledLabel(
                    "No conversations found. Start a new Chat.", "ua-chat-sidebar-hint"));
            WorkspaceTypography.ApplyTree(entries);
            if (listScroll != null)
            {
                var scroller = listScroll;
                var version = ++renderVersion;
                scroller.schedule.Execute(() =>
                {
                    if (scroller.panel != null && scroller == listScroll &&
                        version == renderVersion)
                        scroller.scrollOffset = new UnityEngine.Vector2(0f,
                            UnityEngine.Mathf.Min(previousOffset,
                                scroller.verticalScroller.highValue));
                }).ExecuteLater(35);
            }
        }

        private static (string text, string css) ConversationStatus(
            WorkspaceChatConversation conversation)
        {
            if (conversation.messages == null || conversation.messages.Count == 0)
                return ("New", "ua-chat-state-neutral");
            var latest = conversation.messages[conversation.messages.Count - 1];
            if (latest.role == "user") return ("Pending", "ua-chat-state-neutral");
            switch (latest.state)
            {
                case "running":
                case "streaming": return ("Running", "ua-chat-state-running");
                case "complete": return ("Completed", "ua-chat-state-complete");
                case "interrupted": return ("Interrupted", "ua-chat-state-warning");
                case "blocked": return ("Blocked", "ua-chat-state-warning");
                default: return ("Unknown", "ua-chat-state-neutral");
            }
        }

        private void ShowMenu(string id, VisualElement anchor) =>
            WorkspacePopupMenu.Show(anchor, ConversationActions(id), 230f);

        private WorkspaceMenuItem[] ConversationActions(string id) =>
            new[]
            {
                WorkspaceMenuItem.Option("Rename", () => BeginRename(id)),
                WorkspaceMenuItem.Option("Archive", () => Archive(id)),
                WorkspaceMenuItem.Divider(),
                WorkspaceMenuItem.Option("Delete", () => Delete(id))
            };

        private void BeginRename(string id)
        {
            var conversation = WorkspaceChatController.History.Find(id);
            if (conversation == null) return;
            renameId = id;
            renameDraft = conversation.title;
            Refresh(true);
        }

        private void SaveRename(string id)
        {
            try
            {
                WorkspaceChatController.Rename(id, renameDraft);
                renameId = null;
                Refresh(true);
            }
            catch (Exception ex) { EditorUtility.DisplayDialog("Rename Chat", ex.Message, "OK"); }
        }

        private void Archive(string id)
        {
            if (!EditorUtility.DisplayDialog("Archive conversation?",
                "Archive this conversation? It will be hidden from the active chat list.",
                "Archive", "Cancel")) return;
            try
            {
                WorkspaceChatController.Archive(id);
                selected(WorkspaceChatController.SelectedId);
                Refresh(true);
            }
            catch (Exception ex) { EditorUtility.DisplayDialog("Archive Chat", ex.Message, "OK"); }
        }

        private void Delete(string id)
        {
            if (!EditorUtility.DisplayDialog("Delete conversation?",
                "Permanently delete this conversation from the new Workspace Chat history?",
                "Delete", "Cancel")) return;
            try
            {
                WorkspaceChatController.Delete(id);
                selected(WorkspaceChatController.SelectedId);
                Refresh(true);
            }
            catch (Exception ex) { EditorUtility.DisplayDialog("Delete Chat", ex.Message, "OK"); }
        }

        internal void SetCompact(bool hidden, bool fullWidth = false)
        {
            root.style.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;
            root.style.width = fullWidth ? Length.Percent(100) : new Length(254);
        }
    }
}
