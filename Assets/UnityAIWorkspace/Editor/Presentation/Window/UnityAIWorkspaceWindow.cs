using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Single Unity Editor entry point. Page controllers own their own content and state.
    public sealed class UnityAIWorkspaceWindow : EditorWindow
    {
        private const string Overview = "overview";
        private const string Tasks = "tasks";
        private const string Chat = "chat";
        private const string Modules = "modules";
        private const string Knowledge = "knowledge";
        private const string Skills = "skills";
        private const string Agent = "agent";
        private const string Connections = "connections";

        private static readonly string[] PageIds =
            { Overview, Chat, Tasks, Modules, Knowledge, Skills, Agent, Connections };
        private static readonly string[] PageLabels =
            { "Overview", "Chat", "Tasks", "Modules", "Project Knowledge", "Skills", "Agent", "MCP Connections" };

        [SerializeField] private string activePage = Overview;

        // The controller owns Codex runtime state without creating a hidden EditorWindow.
        private WorkspaceCodexRuntimeController codexRuntime;
        private WorkspaceTaskDashboard dashboard;
        private WorkspaceKnowledgePage knowledgePage;
        private WorkspaceAgentPage agentPage;
        private WorkspaceChatPage chatPage;
        private WorkspaceConnectionsPage connectionsPage;
        private WorkspaceModulesPage modulesPage;
        private WorkspaceSkillsPage skillsPage;
        private WorkspaceTooltipLayer tooltipLayer;
        private VisualElement content;
        private VisualElement navBar;
        private VisualElement brandIdentity;
        private Label brandTitle, projectNameLabel;
        private Label agentStatus;
        private Label planningStatus;
        private Label mcpStatus;
        private string lastUiAuditIssue = "";

        [MenuItem("Tools/Unity AI Workspace/Diagnostics/Audit Visible UI Layout", false, 260)]
        private static void AuditVisibleUiFromMenu()
        {
            var window = Resources.FindObjectsOfTypeAll<UnityAIWorkspaceWindow>()
                .FirstOrDefault(x => x != null && x.rootVisualElement.panel != null);
            if (window == null)
            {
                Debug.LogWarning("[Unity AI Workspace UI] Open the Workspace window before auditing.");
                return;
            }
            window.CheckVisualLayout(true);
        }

        [MenuItem("Tools/Unity AI Workspace/Open", false, 100)]
        private static void Open()
        {
            var window = GetWindow<UnityAIWorkspaceWindow>("AI Workspace");
            window.Show();
            window.Focus();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("AI Workspace");
            minSize = new Vector2(360, 420);
            if (Array.IndexOf(PageIds, activePage) < 0) activePage = Overview;
        }

        private void CreateGUI()
        {
            tooltipLayer?.Dispose();
            tooltipLayer = null;
            var root = rootVisualElement;
            root.Clear();
            root.styleSheets.Clear();
            var theme = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                WorkspaceStoragePaths.EditorStyleAssetPath);
            if (theme != null) root.styleSheets.Add(theme);
            else Debug.LogWarning("[Unity AI Workspace] UI stylesheet missing.");
            root.AddToClassList("ua-root");
            WorkspaceTypography.ApplyTo(root);
            root.style.flexGrow = 1;
            root.style.minHeight = 0;
            root.style.overflow = Overflow.Hidden;
            navBar = null;
            content = null;
            dashboard = null;
            knowledgePage = null;
            agentPage = null;
            chatPage = null;
            connectionsPage = null;
            modulesPage = null;
            skillsPage = null;

            var header = new VisualElement();
            header.AddToClassList("ua-header");
            var identity = new VisualElement();
            brandIdentity = identity;
            identity.style.width = 245;
            identity.style.minWidth = 245;
            identity.style.flexShrink = 0;
            brandTitle = WorkspaceTaskDashboard.StyledLabel(
                "◆  Unity AI Workspace", "ua-brand");
            projectNameLabel = WorkspaceTaskDashboard.StyledLabel(
                "Project: " + Path.GetFileName(Path.GetDirectoryName(Application.dataPath)),
                "ua-project-label");
            brandTitle.tooltip = "Unity AI Workspace — " + projectNameLabel.text;
            identity.Add(brandTitle);
            identity.Add(projectNameLabel);
            header.Add(identity);
            var spacer = new VisualElement();
            spacer.AddToClassList("ua-spacer");
            header.Add(spacer);
            // Keep Settings in a reserved action slot. Optional status text is
            // hidden progressively on narrower docks instead of overlapping it.
            var actions = new VisualElement();
            actions.AddToClassList("ua-header-actions");
            var statuses = new VisualElement();
            statuses.AddToClassList("ua-header-statuses");
            agentStatus = WorkspaceTaskDashboard.StyledLabel("", "ua-status");
            planningStatus = WorkspaceTaskDashboard.StyledLabel("", "ua-status");
            mcpStatus = WorkspaceTaskDashboard.StyledLabel("", "ua-status");
            statuses.Add(agentStatus);
            statuses.Add(planningStatus);
            statuses.Add(mcpStatus);
            actions.Add(statuses);
            var settingsButton = WorkspaceTaskDashboard.ActionButton(
                "Settings", () => Navigate(Agent));
            settingsButton.AddToClassList("ua-settings-button");
            actions.Add(settingsButton);
            header.Add(actions);
            root.Add(header);

            var navScroller = new ScrollView(ScrollViewMode.Horizontal);
            navScroller.style.flexShrink = 0;
            navScroller.style.height = 54;
            navScroller.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            navScroller.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            navBar = new VisualElement();
            navBar.AddToClassList("ua-nav");
            navScroller.Add(navBar);
            root.Add(navScroller);

            content = new VisualElement();
            content.style.flexGrow = 1;
            content.style.minHeight = 0;
            content.style.overflow = Overflow.Hidden;
            root.Add(content);
            BuildNavigation();
            DrawActivePage();
            WorkspaceTypography.ApplyTree(root);
            // One shared hover presentation for all UI Toolkit tooltips across pages.
            tooltipLayer = new WorkspaceTooltipLayer(root);
            root.schedule.Execute(() => WorkspaceTypography.Report(root)).ExecuteLater(750);
            root.schedule.Execute(CheckVisualLayout).ExecuteLater(900);
            RefreshStatuses();
            root.RegisterCallback<GeometryChangedEvent>(_ => UpdateResponsiveLayout());
            UpdateResponsiveLayout();
            root.schedule.Execute(() =>
            {
                RefreshStatuses();
                dashboard?.Tick();
                knowledgePage?.Tick();
                agentPage?.Refresh();
                connectionsPage?.RefreshStatus();
                chatPage?.Tick();
            }).Every(2000);
        }

        private void BuildNavigation()
        {
            if (navBar == null) return;
            navBar.Clear();
            for (var i = 0; i < PageIds.Length; i++)
            {
                var id = PageIds[i];
                var button = new Button(() => Navigate(id)) { text = PageLabels[i] };
                button.AddToClassList("ua-nav-button");
                button.style.unityTextAlign = TextAnchor.MiddleCenter;
                if (activePage == id) button.AddToClassList("ua-nav-active");
                if (id == Connections)
                    button.tooltip = "MCP server, authorized clients, tools, permissions and remote access";
                WorkspaceTypography.ApplyTo(button);
                navBar.Add(button);
            }
        }

        private void Navigate(string page)
        {
            // Re-selecting the active tab must not rebuild forms or discard drafts.
            // Explicit tasks/<id> navigation still routes to the requested session.
            if (page == activePage) return;
            if (activePage == Modules && page != Modules && modulesPage != null &&
                !modulesPage.ConfirmLeave()) return;
            if (page != null && page.StartsWith("tasks/", StringComparison.Ordinal))
            {
                var taskId = page.Substring("tasks/".Length);
                activePage = Tasks;
                BuildNavigation();
                DrawActivePage();
                dashboard?.SelectTask(taskId);
                return;
            }
            if (Array.IndexOf(PageIds, page) < 0) return;
            activePage = page;
            BuildNavigation();
            DrawActivePage();
        }

        private void DrawActivePage()
        {
            if (content == null) return;
            content.Clear();
            content.schedule.Execute(CheckVisualLayout).ExecuteLater(400);
            dashboard = null;
            agentPage = null;
            chatPage = null;
            connectionsPage = null;
            knowledgePage = null;
            modulesPage = null;
            skillsPage = null;
            if (activePage == Chat)
            {
                chatPage = new WorkspaceChatPage(Navigate);
                content.Add(chatPage.Build());
                WorkspaceTypography.ApplyTree(content);
                UpdateResponsiveLayout();
                return;
            }
            if (activePage == Agent)
            {
                if (codexRuntime == null) codexRuntime = new WorkspaceCodexRuntimeController();
                agentPage = new WorkspaceAgentPage(codexRuntime, Navigate);
                content.Add(agentPage.Build());
                WorkspaceTypography.ApplyTree(content);
                UpdateResponsiveLayout();
                return;
            }
            if (activePage == Connections)
            {
                connectionsPage = new WorkspaceConnectionsPage(() => Navigate(Agent));
                content.Add(connectionsPage.Build());
                WorkspaceTypography.ApplyTree(content);
                UpdateResponsiveLayout();
                return;
            }
            if (activePage == Knowledge)
            {
                knowledgePage = new WorkspaceKnowledgePage(Navigate);
                content.Add(knowledgePage.Build());
                WorkspaceTypography.ApplyTree(content);
                UpdateResponsiveLayout();
                return;
            }
            if (activePage == Skills)
            {
                skillsPage = new WorkspaceSkillsPage();
                content.Add(skillsPage.Build());
                WorkspaceTypography.ApplyTree(content);
                UpdateResponsiveLayout();
                return;
            }
            if (activePage == Modules)
            {
                modulesPage = new WorkspaceModulesPage();
                content.Add(modulesPage.Build());
                WorkspaceTypography.ApplyTree(content);
                UpdateResponsiveLayout();
                return;
            }
            if (activePage == Overview || activePage == Tasks)
            {
                dashboard = new WorkspaceTaskDashboard(Navigate);
                content.Add(dashboard.Build(activePage == Overview));
                WorkspaceTypography.ApplyTree(content);
                UpdateResponsiveLayout();
                return;
            }
        }

        private void UpdateResponsiveLayout()
        {
            var width = content == null ? position.width : content.resolvedStyle.width;
            if (float.IsNaN(width) || width <= 0) width = position.width;
            dashboard?.SetCompact(Mathf.Max(300, width - 24));
            agentPage?.SetCompact(Mathf.Max(300, width - 24));
            chatPage?.SetCompact(Mathf.Max(300, width - 24));
            if (brandIdentity != null)
            {
                var veryNarrow = width < 460;
                var brandWidth = veryNarrow ? 155 : width < 520 ? 195 : 245;
                brandIdentity.style.width = brandWidth;
                brandIdentity.style.minWidth = brandWidth;
                if (brandTitle != null)
                    brandTitle.text = veryNarrow ? "AI Workspace" : "◆  Unity AI Workspace";
                if (projectNameLabel != null)
                    projectNameLabel.style.display = veryNarrow ?
                        DisplayStyle.None : DisplayStyle.Flex;
            }
            // Reserve room for the Settings action and the project title at
            // all window sizes; secondary status is always available in Agent.
            if (planningStatus != null)
                planningStatus.style.display = width < 1400 ? DisplayStyle.None : DisplayStyle.Flex;
            if (mcpStatus != null)
                mcpStatus.style.display = width < 1400 ? DisplayStyle.None : DisplayStyle.Flex;
            if (agentStatus != null)
                agentStatus.style.display = width < 900 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // Passive measurement of the active page. Scrollable content is intentionally
        // excluded: its off-screen children are expected to extend beyond the viewport.
        private void CheckVisualLayout() => CheckVisualLayout(false);

        private void CheckVisualLayout(bool manual)
        {
            if (content == null || content.panel == null) return;
            var viewport = content.worldBound;
            if (viewport.width < 1f || viewport.height < 1f) return;
            var problems = new List<string>();
            var pageRoot = content.Children().FirstOrDefault();
            if (pageRoot != null && pageRoot.resolvedStyle.display != DisplayStyle.None)
            {
                var bounds = pageRoot.worldBound;
                if (bounds.width > 0f && bounds.height > 0f &&
                    (bounds.xMin < viewport.xMin - 3f || bounds.xMax > viewport.xMax + 3f ||
                     bounds.yMin < viewport.yMin - 3f || bounds.yMax > viewport.yMax + 3f))
                    problems.Add("page root extends outside its viewport");
            }
            // These anchors must stay visible even when the rest of a page scrolls.
            var anchors = new[] {
                "ua-session-toolbar", "ua-session-header", "ua-session-composer",
                "ua-chat-composer", "ua-knowledge-header", "ua-agent-page",
                "ua-mcp-page", "ua-modules-page", "ua-skills-page"
            };
            foreach (var css in anchors)
            {
                var item = content.Q<VisualElement>(className: css);
                if (item == null || item.resolvedStyle.display == DisplayStyle.None) continue;
                var bounds = item.worldBound;
                if (bounds.width <= 0f || bounds.height <= 0f) continue;
                if (bounds.xMin < viewport.xMin - 3f || bounds.xMax > viewport.xMax + 3f ||
                    bounds.yMin < viewport.yMin - 3f || bounds.yMax > viewport.yMax + 3f)
                    problems.Add(css + " extends outside the page viewport");
            }
            // Measure controls inside the rows that previously overlapped.
            // Only sibling bounds are compared, so a button's internal label
            // cannot be mistaken for an overlapping neighboring control.
            var actionGroups = new[] {
                "ua-modules-header", "ua-modules-actions", "ua-modules-tabs",
                "ua-skills-tabs", "ua-skills-heading", "ua-knowledge-tabs",
                "ua-knowledge-header-actions", "ua-chat-composer-footer",
                "ua-session-toolbar", "ua-modules-field"
            };
            foreach (var css in actionGroups)
            {
                var group = content.Q<VisualElement>(className: css);
                if (group == null || group.resolvedStyle.display == DisplayStyle.None) continue;
                var children = group.Children().Where(x =>
                    x.resolvedStyle.display != DisplayStyle.None &&
                    x.worldBound.width > 2f && x.worldBound.height > 2f &&
                    x.worldBound.Overlaps(viewport)).ToArray();
                for (var i = 0; i < children.Length; i++)
                    for (var j = i + 1; j < children.Length; j++)
                    {
                        var one = children[i].worldBound;
                        var two = children[j].worldBound;
                        if (Mathf.Min(one.xMax, two.xMax) -
                                Mathf.Max(one.xMin, two.xMin) > 3f &&
                            Mathf.Min(one.yMax, two.yMax) -
                                Mathf.Max(one.yMin, two.yMin) > 3f)
                            problems.Add(css + " child overlap at items " + i + " and " + j);
                    }
            }
            // A zero-size TextField is unusable even when its parent page fits.
            // Only report currently visible fields; offscreen scroller children
            // are deliberately excluded.
            var fields = content.Query<TextField>().ToList();
            var visibleFields = 0;
            foreach (var field in fields)
            {
                if (!IsRenderedInViewport(field, viewport)) continue;
                visibleFields++;
                if (field.worldBound.width < 45f || field.worldBound.height < 22f)
                    problems.Add("TextField has unusable bounds: " +
                        Mathf.RoundToInt(field.worldBound.width) + "x" +
                        Mathf.RoundToInt(field.worldBound.height));
                var editable = field.Q<VisualElement>(
                    className: TextField.inputUssClassName);
                if (editable != null && editable.resolvedStyle.display != DisplayStyle.None &&
                    (editable.worldBound.width < 24f || editable.worldBound.height < 16f))
                    problems.Add("TextField inner input is collapsed");
            }
            // The original Overview card/recent-activity overlap check.
            if (activePage == Overview)
            {
                var cards = content.Q<VisualElement>(className: "ua-overview-cards");
                var recent = content.Q<VisualElement>(className: "ua-overview-activity");
                if (cards != null && recent != null && recent.worldBound.height > 0f)
                    foreach (var card in cards.Children())
                        if (card.worldBound.height > 0f &&
                            card.worldBound.yMax > recent.worldBound.yMin + 2f)
                        {
                            problems.Add("Overview card overlaps recent activity");
                            break;
                        }
            }
            var result = problems.Count == 0 ? "No measured anchor overflow" :
                string.Join("; ", problems.Distinct().ToArray());
            var signature = activePage + "|" + Mathf.RoundToInt(viewport.width) + "x" +
                Mathf.RoundToInt(viewport.height) + "|" + result;
            if (manual)
                Debug.Log("[Unity AI Workspace UI] " + activePage + " · " +
                    Mathf.RoundToInt(viewport.width) + "x" + Mathf.RoundToInt(viewport.height) +
                    " · " + result + " · visible inputs " + visibleFields +
                    "/" + fields.Count +
                    ". Visual glyphs, clipped text and pointer/focus behavior still need manual inspection.");
            if (problems.Count > 0 && signature != lastUiAuditIssue)
                Debug.LogWarning("[Unity AI Workspace UI] " + signature);
            lastUiAuditIssue = signature;
        }

        // A Foldout may retain TextFields in the tree while hiding its whole
        // content hierarchy. Their 0x0 bounds must not be treated as visible
        // collapsed inputs. Check every ancestor, not only the TextField.
        private bool IsRenderedInViewport(VisualElement element, Rect viewport)
        {
            if (element == null) return false;
            for (var node = element; node != null && node != content; node = node.parent)
            {
                if (node.resolvedStyle.display == DisplayStyle.None ||
                    node.resolvedStyle.visibility != Visibility.Visible ||
                    node.worldBound.width < 1f || node.worldBound.height < 1f)
                    return false;
            }
            return element.worldBound.Overlaps(viewport);
        }

        private void RefreshStatuses()
        {
            if (agentStatus == null) return;
            var provider = WorkspaceAgentProviderHost.Active;
            var connection = WorkspaceAgentConnectionStatus.From(provider);
            var display = WorkspaceAgentUiState.Current;
            agentStatus.text = display.Name + ": " + display.Status;
            agentStatus.tooltip = display.Detail;
            var features = provider as IWorkspaceAgentProviderFeatures;
            planningStatus.text = "Tasks: " +
                (features != null && !features.SupportsTaskTurns ? "Unsupported" :
                    provider.CanStartTurn ? "Available" : "Not ready");
            planningStatus.tooltip = provider.DisplayName + " — " + connection.Detail;
            mcpStatus.text = "MCP: " + (WorkspaceMcpService.Running ? "Listening" : "Stopped");
            mcpStatus.tooltip = "Shared MCP server is independent of Active Agent. " +
                WorkspaceAgentUiState.McpAccessSummary;
        }

        private void OnDisable()
        {
            tooltipLayer?.Dispose();
            tooltipLayer = null;
            codexRuntime?.Dispose();
            codexRuntime = null;
            dashboard = null;
            agentPage = null;
            chatPage = null;
            modulesPage = null;
            skillsPage = null;
        }
    }
}
