using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Unity UI Toolkit shell for project research only. Task execution is not
    // reachable from this page; data and model turns are owned by Chat services.
    internal sealed class WorkspaceChatPage
    {
        private readonly Action<string> navigate;
        private readonly VisualElement root = new VisualElement();
        private readonly VisualElement layout = new VisualElement();
        private readonly VisualElement center = new VisualElement();
        private WorkspaceChatSidebar sidebar;
        private WorkspaceChatMessagesView messages;
        private WorkspaceChatComposer composer;
        private Label title, state, knowledgeState, storageWarning;
        private Button historyButton, agentButton;
        private bool showHistory, compact;
        private string lastStatus = "";
        private string lastKnowledgeStatus = "";
        private string lastConnectionSignature = "";
        private int lastRevision = -1;

        internal WorkspaceChatPage(Action<string> navigateTo)
        {
            navigate = navigateTo ?? throw new ArgumentNullException(nameof(navigateTo));
        }

        internal VisualElement Build()
        {
            root.Clear();
            root.AddToClassList("ua-page");
            root.AddToClassList("ua-chat-page");
            root.style.overflow = Overflow.Hidden;
            root.style.flexGrow = 1;
            root.style.minHeight = 0;

            layout.AddToClassList("ua-chat-layout");
            sidebar = new WorkspaceChatSidebar(OnConversationSelected);
            layout.Add(sidebar.Build());

            center.AddToClassList("ua-chat-center");
            var heading = new VisualElement();
            heading.AddToClassList("ua-chat-conversation-head");
            historyButton = WorkspaceTaskDashboard.ActionButton("History", () =>
            {
                showHistory = !showHistory;
                UpdateLayout();
            });
            heading.Add(historyButton);
            var titleHolder = new VisualElement();
            titleHolder.style.flexGrow = 1;
            titleHolder.style.minWidth = 0;
            title = WorkspaceTaskDashboard.StyledLabel("", "ua-chat-conversation-title");
            titleHolder.Add(title);
            state = WorkspaceTaskDashboard.StyledLabel("", "ua-chat-connection-status");
            titleHolder.Add(state);
            knowledgeState = WorkspaceTaskDashboard.StyledLabel("",
                "ua-chat-knowledge-status");
            titleHolder.Add(knowledgeState);
            heading.Add(titleHolder);
            agentButton = WorkspaceTaskDashboard.ActionButton("Agent", () => navigate("agent"));
            heading.Add(agentButton);
            center.Add(heading);

            var note = WorkspaceTaskDashboard.StyledLabel(
                "Project access · Read-only  |  Unity assets, scenes and scripts  |  " +
                "For changes and testing, use Tasks.", "ua-chat-readonly-banner");
            center.Add(note);
            messages = new WorkspaceChatMessagesView();
            center.Add(messages.Build());

            composer = new WorkspaceChatComposer(WorkspaceChatController.Send,
                WorkspaceChatController.Stop, () => navigate("agent"));
            center.Add(composer.Build());
            storageWarning = WorkspaceTaskDashboard.StyledLabel("", "ua-agent-notice");
            center.Add(storageWarning);
            layout.Add(center);
            root.Add(layout);
            WorkspaceTypography.ApplyTree(root);

            if (string.IsNullOrEmpty(WorkspaceChatController.SelectedId) &&
                WorkspaceChatController.History.Items.Any(c => !c.archived) &&
                !WorkspaceChatController.Busy)
            {
                var latest = WorkspaceChatController.History.Items
                    .Where(c => !c.archived)
                    .OrderByDescending(c => c.updatedUtc, StringComparer.Ordinal).First();
                WorkspaceChatController.Select(latest.id);
            }
            Refresh(true);
            return root;
        }

        private void OnConversationSelected(string id)
        {
            showHistory = false;
            Refresh(true);
            UpdateLayout();
        }

        internal void Tick()
        {
            var revision = WorkspaceChatController.Revision;
            var status = WorkspaceChatController.Status ?? "";
            var connection = ConnectionSignature();
            if (revision != lastRevision || status != lastStatus ||
                lastKnowledgeStatus != WorkspaceChatKnowledgeGateway.DisplayStatus ||
                connection != lastConnectionSignature)
                Refresh();
            else composer?.Refresh();
        }

        private static string ConnectionSignature()
        {
            var provider = WorkspaceAgentProviderHost.Active;
            var display = WorkspaceAgentUiState.Current;
            return provider.ProviderId + "|" + display.Choice + "|" +
                display.Status + "|" + display.Detail + "|" +
                provider.CanStartTurn;
        }

        private void Refresh(bool force = false)
        {
            if (title == null) return;
            lastRevision = WorkspaceChatController.Revision;
            lastStatus = WorkspaceChatController.Status ?? "";
            lastKnowledgeStatus = WorkspaceChatKnowledgeGateway.DisplayStatus;
            lastConnectionSignature = ConnectionSignature();
            sidebar.Refresh(force);
            messages.Refresh(force);
            composer.Refresh(force);
            var selected = WorkspaceChatController.History.Find(WorkspaceChatController.SelectedId);
            title.text = selected == null ? "New Chat" : selected.title;
            var provider = WorkspaceAgentProviderHost.Active;
            var connected = WorkspaceChatController.Ready;
            var isCodex = provider.ProviderId == WorkspaceCodexAgentProvider.Id;
            var display = WorkspaceAgentUiState.Current;
            state.text = lastStatus.StartsWith("Preparing Project Knowledge",
                    StringComparison.Ordinal) ?
                "Chat: Preparing project context…" :
                WorkspaceChatController.Busy ? "Chat: " + display.Name + " running · Read-only" :
                !connected && isCodex && WorkspaceCodexPlanningHost.Busy ?
                    "Chat: Waiting for Codex turn" :
                "Chat: " + display.Name + " · " +
                    (isCodex && connected ? "Ready · Read-only" : display.Status);
            state.tooltip = display.Detail;
            knowledgeState.text = "Project Knowledge: " + lastKnowledgeStatus;
            knowledgeState.tooltip = "Structure/revision readiness, not proof " +
                "of gameplay behavior. Chat also inspects selected live scene/source.";
            state.EnableInClassList("ua-chat-connection-ready",
                isCodex && connected && !WorkspaceChatController.Busy);
            state.EnableInClassList("ua-chat-connection-working",
                WorkspaceChatController.Busy);
            state.EnableInClassList("ua-chat-connection-offline", !connected);
            agentButton.style.display = WorkspaceChatController.Ready ?
                DisplayStyle.None : DisplayStyle.Flex;
            composerRootDisplay(true);
            var storeError = WorkspaceChatController.History.Error;
            var sessionStatus = WorkspaceChatController.Status ?? "";
            storageWarning.text = !string.IsNullOrWhiteSpace(storeError) ? storeError :
                sessionStatus.StartsWith("Blocked:", StringComparison.Ordinal) ||
                sessionStatus.StartsWith("Chat failed", StringComparison.Ordinal) ||
                sessionStatus.StartsWith("Outcome unknown", StringComparison.Ordinal) ?
                    sessionStatus : "";
            storageWarning.style.display = string.IsNullOrWhiteSpace(storageWarning.text) ?
                DisplayStyle.None : DisplayStyle.Flex;
        }

        private void composerRootDisplay(bool enabled)
        {
            var host = center.Q<VisualElement>(className: "ua-chat-composer");
            if (host != null)
                host.style.display = enabled ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal void SetCompact(float width)
        {
            // Prioritize the conversation at dock widths that would otherwise
            // leave only a narrow central message column.
            compact = width < 1050;
            UpdateLayout();
        }

        private void UpdateLayout()
        {
            if (sidebar == null) return;
            sidebar.SetCompact(compact && !showHistory, compact && showHistory);
            center.style.display = compact && showHistory ?
                DisplayStyle.None : DisplayStyle.Flex;
            historyButton.style.display = compact ?
                DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
