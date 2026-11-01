using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Guided configuration for either direct Claude CLI or external MCP.
    // Setup never silently selects a provider, installs a binary or sends a model turn.
    internal sealed class WorkspaceExternalAgentSetupView
    {
        private readonly Action close;
        private readonly Action openMcpSetup;
        private readonly VisualElement root = new VisualElement();
        private readonly Label[] steps = new Label[4];
        private Label providerName, providerDescription, selectedNotice;
        private Label installation, installationHint, connectionState;
        private Label account, runner, status;
        private Button chooseExecutable, autoDetect, checkSignIn;
        private string notice = "";
        private bool claude;

        internal WorkspaceExternalAgentSetupView(Action onClose, Action onOpenMcp)
        {
            close = onClose ?? throw new ArgumentNullException(nameof(onClose));
            openMcpSetup = onOpenMcp ?? throw new ArgumentNullException(nameof(onOpenMcp));
        }

        internal VisualElement Build()
        {
            root.AddToClassList("ua-agent-onboarding");
            return root;
        }

        internal void Show(string agent)
        {
            if (agent != "claude" && agent != "external-mcp")
                throw new ArgumentException("Unsupported Agent setup.");
            claude = agent == "claude";
            notice = "";
            root.Clear();

            var header = new VisualElement();
            header.AddToClassList("ua-headerline");
            header.Add(WorkspaceTaskDashboard.StyledLabel(
                "Set up your AI Agent", "ua-section-title"));
            header.Add(WorkspaceTaskDashboard.ActionButton("Back to Agent", close));
            root.Add(header);
            root.Add(WorkspaceTaskDashboard.StyledLabel(
                "Configuration does not change the active Agent or start a model turn.",
                "ua-small"));

            var provider = Card("AVAILABLE PROVIDER");
            providerName = WorkspaceTaskDashboard.StyledLabel("", "ua-agent-provider-title");
            providerDescription = WorkspaceTaskDashboard.StyledLabel("", "ua-small");
            selectedNotice = WorkspaceTaskDashboard.StyledLabel("", "ua-subtle");
            provider.Add(providerName);
            provider.Add(providerDescription);
            provider.Add(selectedNotice);
            root.Add(provider);

            var installCard = Card(claude ? "CLAUDE CLI" : "EXTERNAL MCP CLIENT");
            installation = WorkspaceTaskDashboard.StyledLabel("", "ua-small");
            installation.style.whiteSpace = WhiteSpace.Normal;
            installation.style.minWidth = 0;
            installCard.Add(installation);
            var installActions = Actions();
            if (claude)
            {
                chooseExecutable = WorkspaceTaskDashboard.ActionButton(
                    "Choose claude.exe", ChooseClaude);
                autoDetect = WorkspaceTaskDashboard.ActionButton(
                    "Auto detect", AutoDetectClaude);
                installActions.Add(chooseExecutable);
                installActions.Add(autoDetect);
                installActions.Add(WorkspaceTaskDashboard.ActionButton(
                    "Claude installation guide", () =>
                        Application.OpenURL("https://code.claude.com/docs/en/setup")));
            }
            else
                installActions.Add(WorkspaceTaskDashboard.ActionButton(
                    "Manage MCP clients", openMcpSetup));
            installCard.Add(installActions);
            installationHint = WorkspaceTaskDashboard.StyledLabel("", "ua-subtle");
            installCard.Add(installationHint);
            root.Add(installCard);

            var progress = Card("SETUP PROGRESS");
            for (var i = 0; i < steps.Length; i++)
            {
                steps[i] = WorkspaceTaskDashboard.StyledLabel(
                    "", "ua-agent-setup-step");
                progress.Add(steps[i]);
            }
            root.Add(progress);

            var connection = Card("CONNECTION");
            connectionState = WorkspaceTaskDashboard.StyledLabel("", "ua-small");
            account = WorkspaceTaskDashboard.StyledLabel("", "ua-small");
            runner = WorkspaceTaskDashboard.StyledLabel("", "ua-small");
            status = WorkspaceTaskDashboard.StyledLabel("", "ua-agent-notice");
            connection.Add(connectionState);
            connection.Add(account);
            connection.Add(runner);
            var controls = Actions();
            if (claude)
            {
                checkSignIn = WorkspaceTaskDashboard.ActionButton(
                    "Check Claude sign-in", CheckClaude, true);
                controls.Add(checkSignIn);
                controls.Add(WorkspaceTaskDashboard.ActionButton(
                    "Sign-in instructions", () =>
                        Application.OpenURL("https://code.claude.com/docs/en/cli-reference")));
            }
            else
                controls.Add(WorkspaceTaskDashboard.ActionButton(
                    "MCP server setup", openMcpSetup));
            connection.Add(controls);
            connection.Add(status);
            connection.Add(WorkspaceTaskDashboard.StyledLabel(
                claude ?
                "Claude uses its native local CLI directly. No Python, local MCP " +
                "listener, tunnel or polling runner is needed. In a terminal, run " +
                "'claude auth login' if required. Chat/Task planning is restricted " +
                "to read-only text turns; no Unity tools or file edits are granted." :
                "External MCP requires an authorized client, selected executor, " +
                "running listener and recent polling. Polling alone does not verify " +
                "that any model completed a turn.",
                "ua-subtle"));
            root.Add(connection);
            WorkspaceTypography.ApplyTree(root);
            Refresh();
        }

        internal void Refresh()
        {
            if (providerName == null) return;
            var current = WorkspaceAgentSettings.UiAgentChoice;
            var selected = current == (claude ? "claude" : "external-mcp");
            providerName.text = claude ? "Claude CLI" : "External MCP Agent";
            providerDescription.text = claude ?
                "Local native CLI, independent of the Workspace MCP server." :
                "Authorized external client that communicates through Workspace MCP.";
            selectedNotice.text = selected ? "Active Workspace Agent." :
                "Setup does not select this Agent. Return to Agent and choose it first.";
            if (claude) RefreshClaude(selected);
            else RefreshExternal(selected);
            status.text = notice;
            status.style.display = string.IsNullOrWhiteSpace(notice) ?
                DisplayStyle.None : DisplayStyle.Flex;
        }

        private void RefreshClaude(bool selected)
        {
            var executable = WorkspaceAgentCliProfiles.GetExecutable("claude");
            var found = File.Exists(executable);
            var busy = WorkspaceClaudeCliRuntime.CheckingOrRunning;
            var authenticated = WorkspaceClaudeCliRuntime.Authenticated;
            installation.text = WorkspaceAgentCliProfiles.DescribeClaudeExecutable();
            installationHint.text =
                "No automatic installation or login. Select a native executable " +
                "and check its existing CLI sign-in explicitly.";
            steps[0].text = "1  " + (found ?
                "Native Claude executable detected" : "Choose or install Claude CLI");
            steps[1].text = "2  " + (busy ? "Checking / running" :
                authenticated ? "CLI sign-in verified in this Editor session" :
                "Run 'claude auth login' in terminal, then check sign-in");
            steps[2].text = "3  " +
                "Direct CLI mode: no MCP server, Python or tunnel";
            steps[3].text = "4  " + (selected && WorkspaceClaudeCliRuntime.CanStart ?
                "Ready for restricted Chat / Task planning" :
                "Select Claude and verify sign-in");
            connectionState.text = "Transport: Direct local CLI (MCP-independent)";
            account.text = WorkspaceClaudeCliRuntime.Status;
            runner.text = "Use Chat for questions. Task Tools are not supported by this adapter yet.";
            chooseExecutable.SetEnabled(!busy);
            autoDetect.SetEnabled(!busy);
            checkSignIn.SetEnabled(found && !busy && !WorkspaceAgentTurnRunner.Busy);
        }

        private void RefreshExternal(bool selected)
        {
            var listening = WorkspaceMcpService.Running;
            var polling = WorkspaceExternalAgentClientPresence.RecentlyPolling;
            var executor = WorkspaceMcpClientRegistry.SelectedExecutorId;
            var selectedExecutor = !string.IsNullOrWhiteSpace(executor);
            installation.text = "Connect a compatible external Agent " +
                "and authorize it through MCP Connections.";
            installationHint.text =
                "External clients manage their own CLI, SDK, identity and credentials.";
            steps[0].text = "1  " + (listening ? "Listener running" : "Start MCP listener");
            steps[1].text = "2  " + (selectedExecutor ?
                "Executor selected" : "Authorize and select external executor");
            steps[2].text = "3  " + (polling ?
                "Recent client poll observed" : "Waiting for external client polling");
            steps[3].text = "4  " + (selected && listening && polling && selectedExecutor ?
                "Transport available; model not verified" : "Verify client before using it");
            connectionState.text = "Shared MCP server: " +
                (listening ? "Listening" : "Stopped");
            account.text = WorkspaceExternalAgentClientPresence.DisplayStatus;
            runner.text = "Selected executor: " +
                (selectedExecutor ? "Configured" : "Not configured");
        }

        private void ChooseClaude()
        {
            var saved = WorkspaceAgentCliProfiles.ConfiguredClaudeExecutable;
            var directory = File.Exists(saved) ? Path.GetDirectoryName(saved) :
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var selected = EditorUtility.OpenFilePanel(
                "Choose native Claude executable", directory ?? "", "");
            if (string.IsNullOrWhiteSpace(selected)) return;
            try
            {
                WorkspaceAgentCliProfiles.SetClaudeExecutable(selected);
                notice = "Selected. Check Claude CLI sign-in.";
            }
            catch (Exception ex) { notice = ex.Message; }
            Refresh();
        }

        private void AutoDetectClaude()
        {
            try
            {
                WorkspaceAgentCliProfiles.SetClaudeExecutable("");
                notice = "Auto-detection selected. Check sign-in if CLI exists.";
            }
            catch (Exception ex) { notice = ex.Message; }
            Refresh();
        }

        private void CheckClaude()
        {
            try
            {
                WorkspaceClaudeCliRuntime.BeginAuthCheck();
                notice = "";
            }
            catch (Exception ex) { notice = ex.Message; }
            Refresh();
        }

        private static VisualElement Card(string heading)
        {
            var card = WorkspaceTaskDashboard.Card(heading);
            card.AddToClassList("ua-agent-onboarding-card");
            return card;
        }

        private static VisualElement Actions()
        {
            var actions = new VisualElement();
            actions.AddToClassList("ua-agent-setup-actions");
            actions.style.flexWrap = Wrap.Wrap;
            return actions;
        }
    }
}
