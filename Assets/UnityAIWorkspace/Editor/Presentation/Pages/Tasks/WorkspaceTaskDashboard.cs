using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Overview summarizes active sessions; Tasks have one continuous session view.
    internal sealed class WorkspaceTaskDashboard
    {
        private readonly Action<string> navigate;
        private WorkspaceTaskSessionView sessionView;
        private Label overviewProviderName, overviewProviderStatus, overviewProviderModel;

        internal WorkspaceTaskDashboard(Action<string> navigateToPage)
        {
            navigate = navigateToPage ?? throw new ArgumentNullException(nameof(navigateToPage));
        }

        internal VisualElement Build(bool overview)
        {
            if (!overview)
            {
                sessionView = new WorkspaceTaskSessionView(navigate);
                return sessionView.Build();
            }
            sessionView = null;
            var page = new VisualElement();
            page.AddToClassList("ua-page");
            page.style.flexGrow = 1;
            page.style.minHeight = 0;
            // Overview is a summary, never a second full task editor.
            // This avoids nesting a tall three-column task board in the overview scroll.
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("ua-overview-scroll");
            scroll.Add(BuildCards());
            scroll.Add(BuildOverviewRecent());
            page.Add(scroll);
            return page;
        }

        private VisualElement BuildOverviewRecent()
        {
            var area = new VisualElement();
            area.AddToClassList("ua-overview-activity");
            var header = new VisualElement();
            header.AddToClassList("ua-headerline");
            header.Add(StyledLabel("RECENT TASK SESSIONS", "ua-section-title"));
            header.Add(ActionButton("Open Tasks", () => navigate("tasks")));
            area.Add(header);
            try
            {
                var recent = WorkspaceTaskSessionService.List();
                foreach (var warning in recent.Warnings)
                    area.Add(StyledLabel(warning, "ua-amber"));
                foreach (var session in recent.Sessions.Where(x => !x.Archived).Take(4))
                {
                    var entry = Card(session.Info.Title);
                    entry.Add(StyledLabel(session.PendingMessages.Count + " saved request(s) waiting · " +
                        session.Turns.Count + " Agent turn(s)", "ua-small"));
                    var id = session.TaskId;
                    entry.Add(ActionButton("Open session", () => navigate("tasks/" + id)));
                    area.Add(entry);
                }
                if (!recent.Sessions.Any(x => !x.Archived))
                    area.Add(StyledLabel("No active sessions. Create a General Task or choose a guiding Module.",
                        "ua-small"));
            }
            catch (Exception ex) { area.Add(StyledLabel(ex.Message, "ua-amber")); }
            return area;
        }

        private VisualElement BuildCards()
        {
            var strip = new VisualElement();
            strip.AddToClassList("ua-overview-cards");
            strip.style.flexWrap = Wrap.Wrap;
            var project = Card("PROJECT OVERVIEW", "ua-overview-card");
            project.Add(StyledLabel(System.IO.Path.GetFileName(
                System.IO.Path.GetDirectoryName(Application.dataPath)), "ua-value"));
            project.Add(StyledLabel("Unity " + Application.unityVersion, "ua-small"));
            project.Add(StyledLabel("Current scene: " +
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, "ua-subtle"));
            AddOverviewAction(project, "Open Modules", () => navigate("modules"));
            strip.Add(project);

            var agent = Card("AGENT STATUS", "ua-overview-card");
            overviewProviderName = StyledLabel("", "ua-value");
            overviewProviderStatus = StyledLabel("", "ua-small");
            overviewProviderModel = StyledLabel("", "ua-subtle");
            agent.Add(overviewProviderName);
            agent.Add(overviewProviderStatus);
            agent.Add(overviewProviderModel);
            RefreshProviderStatus();
            AddOverviewAction(agent, "Manage Agent", () => navigate("agent"));
            strip.Add(agent);

            var mcp = Card("MCP CONNECTIONS", "ua-overview-card");
            mcp.Add(StyledLabel(WorkspaceMcpService.Running ?
                "Listening locally" : "Server stopped", "ua-value"));
            mcp.Add(StyledLabel(WorkspaceAgentUiState.McpAccessSummary,
                "ua-subtle"));
            mcp.Add(StyledLabel(
                "MCP tools and authorized executors are independent of Active Agent.",
                "ua-small"));
            AddOverviewAction(mcp, "Manage MCP", () => navigate("connections"));
            strip.Add(mcp);

            var knowledge = Card("PROJECT KNOWLEDGE", "ua-overview-card");
            try
            {
                if (WorkspaceTaskContextService.HasIndex)
                {
                    var index = WorkspaceProjectIntelligence.Load();
                    knowledge.Add(StyledLabel(index.indexedCount + " / " +
                        index.totalCandidates, "ua-value"));
                    knowledge.Add(StyledLabel(index.truncated ? "Partial asset index" :
                        "Indexed asset metadata", "ua-amber"));
                }
                else
                    knowledge.Add(StyledLabel("Not indexed", "ua-value"));
            }
            catch (Exception ex) { knowledge.Add(StyledLabel("Index unavailable: " + ex.Message, "ua-small")); }
            AddOverviewAction(knowledge, "Search Assets", () => navigate("knowledge"));
            strip.Add(knowledge);

            var skills = Card("SKILLS", "ua-overview-card");
            try
            {
                skills.Add(StyledLabel(WorkspaceSharedSkillCatalog.Load().Registered.Count +
                    " available", "ua-value"));
                skills.Add(StyledLabel("Shared installed Skill library", "ua-small"));
            }
            catch (Exception ex) { skills.Add(StyledLabel("Skills unavailable: " + ex.Message, "ua-small")); }
            AddOverviewAction(skills, "Manage Skills", () => navigate("skills"));
            strip.Add(skills);

            var tasks = Card("TASK HISTORY", "ua-overview-card");
            try
            {
                var current = WorkspaceTaskSessionService.List();
                tasks.Add(StyledLabel(current.Sessions.Count + " saved sessions", "ua-value"));
                tasks.Add(StyledLabel(current.Sessions.Count(x => !x.Archived) + " active · " +
                    current.Sessions.Count(x => x.Archived) + " archived", "ua-small"));
            }
            catch (Exception ex) { tasks.Add(StyledLabel(ex.Message, "ua-amber")); }
            AddOverviewAction(tasks, "View All Tasks", () => navigate("tasks"));
            strip.Add(tasks);
            return strip;
        }

        private static void AddOverviewAction(VisualElement card, string text, Action onClick)
        {
            var spacer = new VisualElement();
            spacer.AddToClassList("ua-card-action-spacer");
            card.Add(spacer);
            var action = ActionButton(text, onClick);
            action.AddToClassList("ua-card-action");
            card.Add(action);
        }


        internal void SetCompact(float width) => sessionView?.SetCompact(width);

        internal void Tick()
        {
            RefreshProviderStatus();
            sessionView?.Tick();
        }

        internal void Refresh()
        {
            RefreshProviderStatus();
            sessionView?.Refresh();
        }

        internal void SelectTask(string taskId)
        {
            if (sessionView != null) sessionView.SelectTask(taskId);
            else if (!string.IsNullOrEmpty(taskId)) navigate("tasks/" + taskId);
        }

        internal void StartNewTask()
        {
            if (sessionView != null) sessionView.BeginNewTask();
            else navigate("tasks");
        }

        private void RefreshProviderStatus()
        {
            if (overviewProviderName == null) return;
            var provider = WorkspaceAgentProviderHost.Active;
            var display = WorkspaceAgentUiState.Current;
            overviewProviderName.text = display.Name;
            overviewProviderStatus.text = "Connection: " + display.Status;
            overviewProviderStatus.tooltip = display.Detail;
            var features = provider as IWorkspaceAgentProviderFeatures;
            overviewProviderModel.text = features != null && !features.SupportsModelSelection ?
                "Model managed by selected Agent runtime" :
                "Default model: " + Display(WorkspaceAgentSettings.DefaultModel);
        }

        private static string Display(string value) =>
            string.IsNullOrWhiteSpace(value) ? "Provider default" : value;

        internal static VisualElement Divider()
        {
            var divider = new VisualElement();
            divider.AddToClassList("ua-divider");
            return divider;
        }

        internal static Label StyledLabel(string value, string css)
        {
            var label = new Label(value ?? "");
            if (!string.IsNullOrWhiteSpace(css)) label.AddToClassList(css);
            WorkspaceTypography.ApplyTo(label);
            return label;
        }

        internal static VisualElement Card(string heading, string extraClass = null)
        {
            var card = new VisualElement();
            card.AddToClassList("ua-card");
            if (!string.IsNullOrEmpty(extraClass)) card.AddToClassList(extraClass);
            card.Add(StyledLabel(heading, "ua-card-title"));
            return card;
        }

        internal static Button ActionButton(string label, Action action, bool primary = false)
        {
            var button = new Button(action) { text = label };
            button.AddToClassList(primary ? "ua-primary" : "ua-button");
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            WorkspaceTypography.ApplyTo(button);
            return button;
        }

    }
}
