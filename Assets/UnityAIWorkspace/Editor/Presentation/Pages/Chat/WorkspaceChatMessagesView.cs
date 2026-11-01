using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Safe message-only rendering; no Task execution or Unity tool actions here.
    internal sealed class WorkspaceChatMessagesView
    {
        private readonly VisualElement root = new VisualElement();
        private readonly ScrollView scroll = new ScrollView(ScrollViewMode.Vertical);
        private readonly VisualElement entries = new VisualElement();
        private int lastRevision = -1;
        private string lastConversationId;
        private int renderVersion;

        internal VisualElement Build()
        {
            root.AddToClassList("ua-chat-messages-host");
            scroll.AddToClassList("ua-chat-messages-scroll");
            entries.AddToClassList("ua-chat-message-list");
            scroll.Add(entries);
            root.Add(scroll);
            WorkspaceTypography.ApplyTree(root);
            return root;
        }

        internal void Refresh(bool force = false)
        {
            var selectedId = WorkspaceChatController.SelectedId;
            var revision = WorkspaceChatController.Revision;
            if (!force && revision == lastRevision &&
                lastConversationId == selectedId) return;
            // A live answer should not yank the reader away from older messages.
            // Follow the newest message only if the user was already near the bottom
            // or changed conversations.
            var keepReading = lastConversationId == selectedId &&
                scroll.verticalScroller.highValue - scroll.verticalScroller.value > 64f;
            var previousOffset = scroll.scrollOffset.y;
            lastRevision = revision;
            lastConversationId = selectedId;
            entries.Clear();

            var conversation = WorkspaceChatController.History.Find(selectedId);
            if (conversation == null || conversation.messages.Count == 0)
            {
                entries.Add(WorkspaceTaskDashboard.StyledLabel(
                    "Ask about your Unity project\nFind scripts, inspect prefabs, " +
                    "or understand how a system works.", "ua-chat-empty"));
                entries.Add(WorkspaceTaskDashboard.StyledLabel(
                    "Chat uses read-only project evidence. Changes and gameplay tests " +
                    "belong in Tasks.", "ua-chat-empty-hint"));
            }
            else
                foreach (var message in conversation.messages)
                    AddMessage(message.role == "user" ? "You" :
                        string.IsNullOrEmpty(message.providerId) ? "Unknown provider" :
                        WorkspaceAgentProviderHost.Available
                            .FirstOrDefault(x => x.ProviderId == message.providerId)
                            ?.DisplayName ?? message.providerId,
                        message.body, message.role == "user", message.state);
            WorkspaceTypography.ApplyTree(entries);
            var version = ++renderVersion;
            root.schedule.Execute(() =>
            {
                if (scroll.panel == null || version != renderVersion ||
                    entries.childCount == 0) return;
                if (!keepReading)
                    scroll.ScrollTo(entries.ElementAt(entries.childCount - 1));
                else
                    scroll.scrollOffset = new Vector2(scroll.scrollOffset.x,
                        Mathf.Min(previousOffset, scroll.verticalScroller.highValue));
            }).ExecuteLater(20);
        }

        private void AddMessage(string title, string text, bool fromUser, string state)
        {
            var bubble = new VisualElement();
            bubble.AddToClassList("ua-chat-message");
            if (fromUser) bubble.AddToClassList("ua-chat-message-user");
            var head = new VisualElement();
            head.AddToClassList("ua-chat-message-head");
            head.Add(WorkspaceTaskDashboard.StyledLabel(title, "ua-chat-message-author"));
            if (!string.IsNullOrWhiteSpace(state) &&
                state != "complete")
            {
                var tag = WorkspaceTaskDashboard.StyledLabel(
                    state, "ua-chat-message-state");
                if (state == "interrupted" || state == "blocked")
                    tag.AddToClassList("ua-chat-message-warning");
                head.Add(tag);
            }
            bubble.Add(head);
            var content = WorkspaceTaskDashboard.StyledLabel(
                text ?? "", "ua-chat-message-body");
            bubble.Add(content);
            if (!string.IsNullOrEmpty(text) && text.Length > 12)
            {
                var copy = WorkspaceTaskDashboard.ActionButton("Copy", () =>
                    EditorGUIUtility.systemCopyBuffer = text);
                copy.AddToClassList("ua-chat-copy");
                bubble.Add(copy);
            }
            entries.Add(bubble);
        }
    }
}
