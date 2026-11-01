using System;
using System.Linq;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Provider selection, current status and provider-owned setup; no secondary runtime or test runner.
    internal sealed class WorkspaceAgentPage
    {
        private readonly WorkspaceCodexRuntimeController controller;
        private readonly Action<string> navigate;
        private VisualElement root, setupHost;
        private WorkspaceAgentProviderManager manager;
        private WorkspaceAgentSetupContent setup;
        private Label name, state, detail, capabilities, notice, executionReadiness;
        private VisualElement modelSettings;
        private WorkspaceAgentChoice model, effort;
        private string catalogSignature = "";
        private string selectedProvider = "";

        internal WorkspaceAgentPage(WorkspaceCodexRuntimeController runtime, Action<string> navigator)
        {
            controller = runtime ?? throw new ArgumentNullException(nameof(runtime));
            navigate = navigator ?? throw new ArgumentNullException(nameof(navigator));
        }

        internal VisualElement Build()
        {
            root = new VisualElement();
            root.AddToClassList("ua-page");
            root.AddToClassList("ua-agent-page");
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            scroll.contentContainer.AddToClassList("ua-agent-page-content");
            root.Add(scroll);
            scroll.Add(L("Agent", "ua-section-title"));
            var introduction = L(
                "One Active Agent serves Chat and Tasks. MCP access is configured separately.",
                "ua-small");
            introduction.AddToClassList("ua-agent-intro");
            scroll.Add(introduction);
            scroll.Add(B("Refresh status & models", RefreshFromProvider));
            var card = WorkspaceTaskDashboard.Card("ACTIVE PROVIDER");
            name = L("", "ua-agent-provider-title"); state = L("", "ua-small");
            detail = L("", "ua-subtle"); capabilities = L("", "ua-subtle");
            card.Add(name); card.Add(state); card.Add(detail); card.Add(capabilities);
            card.Add(B("Setup", () => OpenProviderSetup(WorkspaceAgentSettings.ProviderId)));
            modelSettings = new VisualElement();
            modelSettings.Add(L("Default model", "ua-small"));
            model = new WorkspaceAgentChoice(value =>
            {
                WorkspaceAgentSettings.DefaultModel = value == "Provider default" ? "" : value;
                WorkspaceAgentSettings.DefaultEffort = "";
                catalogSignature = ""; Refresh();
            });
            modelSettings.Add(model);
            modelSettings.Add(L("Reasoning effort", "ua-small"));
            effort = new WorkspaceAgentChoice(value =>
                WorkspaceAgentSettings.DefaultEffort = value == "Provider default" ? "" : value);
            modelSettings.Add(effort);
            card.Add(modelSettings);
            scroll.Add(card);
            var executionCard = WorkspaceTaskDashboard.Card("EXECUTION READINESS");
            executionCard.Add(L("Read-only diagnostic. No Agent has been granted project mutation authority.", "ua-subtle"));
            executionReadiness = L("", "ua-small");
            executionReadiness.style.whiteSpace = WhiteSpace.Normal;
            executionCard.Add(executionReadiness);
            scroll.Add(executionCard);
            notice = L("", "ua-amber"); scroll.Add(notice);
            manager = new WorkspaceAgentProviderManager(OpenProviderSetup, SelectProvider,
                CanChangeProvider, () => WorkspaceAgentProviderHost.Registrations);
            scroll.Add(manager.Build());
            setupHost = new VisualElement();
            setupHost.AddToClassList("ua-agent-setup-container");
            scroll.Add(setupHost);
            Refresh();
            WorkspaceTypography.ApplyTree(root);
            return root;
        }

        private bool CanChangeProvider() => !controller.SetupBusy &&
            !WorkspaceAgentTurnRunner.Busy && !WorkspaceTaskSessionRunner.Busy &&
            !WorkspaceChatController.Busy && !WorkspaceExternalAgentTurnBroker.Busy &&
            !WorkspaceCodexPlanningHost.Busy && !WorkspaceClaudeCliRuntime.CheckingOrRunning;

        private bool SelectProvider(string id)
        {
            try
            {
                return WorkspaceAgentSelectionPolicy.TrySelect(id,
                    WorkspaceAgentProviderHost.Contains, CanChangeProvider, value =>
                    {
                        WorkspaceAgentSettings.ProviderId = value;
                        selectedProvider = "";
                        catalogSignature = "";
                        setup = null; setupHost.Clear();
                        Refresh();
                    });
            }
            catch (Exception ex) { notice.text = ex.Message; return false; }
        }

        internal void OpenProviderSetup(string providerId)
        {
            try
            {
                var registration = WorkspaceAgentProviderHost.Registration(providerId);
                setup = registration.CreateSetup(new WorkspaceAgentSetupContext(navigate,
                    () => { setup = null; setupHost.Clear(); },
                    type => type == typeof(WorkspaceCodexRuntimeController) ? controller : null));
                setupHost.Clear(); setupHost.Add(setup.Root);
                Refresh();
            }
            catch (Exception ex) { notice.text = ex.Message; }
        }

        private void RefreshFromProvider()
        {
            try
            {
                if (!CanChangeProvider()) throw new InvalidOperationException("Wait for the active operation.");
                var provider = WorkspaceAgentProviderHost.Active;
                var operations = provider as IWorkspaceAgentOperationalCapabilities;
                if (operations != null && operations.CanRefreshStatus) operations.RefreshStatus();
                var catalog = provider as IWorkspaceAgentModelCatalog;
                if (catalog != null && catalog.CanRefresh) catalog.Refresh();
                manager.Invalidate();
                catalogSignature = "";
                notice.text = "";
                Refresh();
            }
            catch (Exception ex) { notice.text = ex.Message; }
        }

        internal void Refresh()
        {
            if (name == null) return;
            var provider = WorkspaceAgentProviderHost.Active;
            var registration = WorkspaceAgentProviderHost.Registration(provider.ProviderId);
            var snapshot = registration.Capabilities;
            name.text = provider.DisplayName;
            state.text = WorkspaceAgentUiState.Current.Status;
            detail.text = provider.Status;
            capabilities.text = "Chat: " + snapshot.Chat +
                " · Task Tools: " + (provider is IWorkspaceAgentToolSession) +
                " · MCP transport independent";
            if (executionReadiness != null)
                executionReadiness.text = WorkspaceAgentExecutionReadiness.Describe(provider);
            manager?.Refresh();
            setup?.Refresh();
            modelSettings.style.display = snapshot.Model ? DisplayStyle.Flex : DisplayStyle.None;
            modelSettings.SetEnabled(CanChangeProvider());
            var catalog = provider as IWorkspaceAgentModelCatalog;
            var values = catalog == null ? Array.Empty<string>() : catalog.AvailableModels.ToArray();
            var levels = catalog == null ? Array.Empty<string>() :
                catalog.EffortsFor(WorkspaceAgentSettings.DefaultModel).ToArray();
            var signature = provider.ProviderId + "|" + string.Join(",", values) + "|" +
                string.Join(",", levels) + "|" + WorkspaceAgentSettings.DefaultModel;
            if (signature != catalogSignature || selectedProvider != provider.ProviderId)
            {
                catalogSignature = signature; selectedProvider = provider.ProviderId;
                model.SetChoices(new[] { "Provider default" }.Concat(values),
                    string.IsNullOrEmpty(WorkspaceAgentSettings.DefaultModel) ?
                        "Provider default" : WorkspaceAgentSettings.DefaultModel);
                effort.SetChoices(new[] { "Provider default" }.Concat(levels),
                    string.IsNullOrEmpty(WorkspaceAgentSettings.DefaultEffort) ?
                        "Provider default" : WorkspaceAgentSettings.DefaultEffort);
            }
        }

        internal void SetCompact(float width)
        {
            if (root == null) return;
            root.style.minWidth = 0;
            root.EnableInClassList("ua-agent-compact", width < 760f);
        }
        private static Label L(string text, string css) => WorkspaceTaskDashboard.StyledLabel(text, css);
        private static Button B(string text, Action action) => WorkspaceTaskDashboard.ActionButton(text, action);
    }
}
