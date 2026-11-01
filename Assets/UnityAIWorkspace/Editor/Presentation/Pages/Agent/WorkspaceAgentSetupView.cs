using System;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Installation, connection and sign-in are separate explicit user actions.
    internal sealed class WorkspaceAgentSetupView
    {
        private readonly WorkspaceCodexRuntimeController controller;
        private readonly Action close;
        private readonly VisualElement root = new VisualElement();
        private Label path, connection, account, status;
        private Button find, choose, install, connect, signIn, disconnect, refresh, cancel;

        internal WorkspaceAgentSetupView(WorkspaceCodexRuntimeController runtime,
            Action<string> navigate, Action onClose)
        {
            controller = runtime ?? throw new ArgumentNullException(nameof(runtime));
            close = onClose ?? throw new ArgumentNullException(nameof(onClose));
        }

        internal VisualElement Build()
        {
            root.Clear();
            root.AddToClassList("ua-agent-onboarding");
            root.Add(L("Set up Codex", "ua-section-title"));
            root.Add(L("One isolated runtime serves Chat and approved Task sessions.", "ua-small"));
            root.Add(B("Back to Agent", close));
            var runtime = WorkspaceTaskDashboard.Card("NATIVE EXECUTABLE");
            path = L("", "ua-small");
            runtime.Add(path);
            find = B("Find installed Codex", () =>
            {
                controller.FindInstalledCodex();
                Refresh();
            });
            find.tooltip = "Search PATH and standard folders for a native Codex executable. No installation or connection.";
            choose = B("Select manually…", controller.SelectCodexExecutable);
            install = B("Install Codex", controller.UpdateCodexFromSetup);
            install.tooltip = "Download and install the official native release only when clicked. No sign-in or connection.";
            cancel = B("Cancel installation", controller.CancelRuntimeSetup);
            runtime.Add(find);
            status = L("", "ua-amber");
            runtime.Add(status);
            runtime.Add(choose); runtime.Add(install); runtime.Add(cancel);
            root.Add(runtime);
            var session = WorkspaceTaskDashboard.Card("CONNECTION & ACCOUNT");
            connection = L("", "ua-small"); account = L("", "ua-small");
            session.Add(connection); session.Add(account);
            connect = B("Connect", controller.ConnectTaskPlanning);
            signIn = B("Sign in", controller.SignInTaskPlanning);
            disconnect = B("Disconnect", controller.DisconnectTaskPlanning);
            refresh = B("Refresh account", controller.RefreshTaskPlanning);
            session.Add(connect); session.Add(signIn); session.Add(refresh); session.Add(disconnect);
            session.Add(B("Open sign-in page", controller.OpenTaskPlanningLoginPage));
            root.Add(session);
            Refresh();
            WorkspaceTypography.ApplyTree(root);
            return root;
        }

        internal void Refresh()
        {
            if (path == null) return;
            path.text = controller.HasDetectedExecutable ? controller.DetectedExecutable : "Native executable not found.";
            connection.text = WorkspaceCodexPlanningHost.Status;
            account.text = WorkspaceCodexPlanningHost.AccountStatus;
            status.text = controller.SetupStatus;
            var busy = controller.SetupBusy || WorkspaceAgentTurnRunner.Busy || WorkspaceTaskSessionRunner.Busy;
            install.text = controller.HasDetectedExecutable ? "Update managed Codex" : "Install Codex";
            find.SetEnabled(controller.CanChangeCodexRuntime);
            choose.SetEnabled(controller.CanChangeCodexRuntime);
            install.SetEnabled(controller.CanChangeCodexRuntime && controller.ManagedInstallAvailable);
            cancel.SetEnabled(controller.SetupBusy);
            connect.SetEnabled(!busy && !WorkspaceCodexPlanningHost.Ready && controller.HasDetectedExecutable);
            signIn.SetEnabled(!busy && WorkspaceCodexPlanningHost.Ready &&
                !WorkspaceCodexPlanningHost.SignedIn && !WorkspaceCodexPlanningHost.LoginPending);
            refresh.SetEnabled(!busy && WorkspaceCodexPlanningHost.Ready && !WorkspaceCodexPlanningHost.Busy);
            disconnect.SetEnabled(!busy && (WorkspaceCodexPlanningHost.Ready || WorkspaceCodexPlanningHost.Busy));
        }

        private static Label L(string text, string css) => WorkspaceTaskDashboard.StyledLabel(text, css);
        private static Button B(string text, Action action) => WorkspaceTaskDashboard.ActionButton(text, action);
    }
}
