using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Independent MCP server/client administration. No Agent CLI setup or
    // legacy shared credentials are configured in this page.
    internal sealed class WorkspaceConnectionsPage
    {
        private readonly Action openAgentCliSetup;

        internal WorkspaceConnectionsPage(Action openAgentCliSetup = null)
        {
            this.openAgentCliSetup = openAgentCliSetup;
        }

        private VisualElement root;
        private VisualElement content;
        private ScrollView pageScroll;
        private int scrollVersion;
        private string notice = "";
        private string newClientName = "";
        // New token is held in memory only; never written to logs/project files.
        private string quickAccessToken;
        private bool advancedOpen;
        private bool remoteAdvancedOpen;
        private const string RemoteChoiceKey = "UnityAIWorkspace.MCP.Remote.SelectedProvider";
        private static string SelectedRemote
        {
            get
            {
                var chosen = EditorPrefs.GetString(RemoteChoiceKey, "");
                if (WorkspaceMcpRemoteAccess.Available.Any(a => a.Id == chosen))
                    return chosen;
                return System.IO.File.Exists(
                    WorkspaceCloudflareMcpRemoteAdapter.FindExecutable()) ?
                    WorkspaceCloudflareMcpRemoteAdapter.AdapterId :
                    WorkspaceNgrokMcpRemoteAdapter.AdapterId;
            }
            set => EditorPrefs.SetString(RemoteChoiceKey, value ?? "");
        }
        private int portDraft;
        private Label serverStatus, serverError;
        private Label clientPresenceStatus;
        private IntegerField portField;
        private TextField endpointField;
        private Button serverAction;
        private Label remoteState, remoteEndpoint, remoteReason;
        private Button remoteAction, remoteCopy;

        // Update dynamic values without recreating focused port/token controls.
        // Agent page calls this periodically while MCP Setup is visible.
        internal void RefreshStatus()
        {
            if (serverStatus == null) return;
            // Do not rebuild the view on each refresh: preserve focused fields,
            // but keep actions synchronized with external server lifecycle changes.
            var listening = WorkspaceMcpService.Running;
            var error = listening ? "" : WorkspaceMcpService.LastError ?? "";
            serverStatus.text = listening ? "Listening" :
                string.IsNullOrWhiteSpace(error) ? "Stopped" : "Error";
            serverStatus.EnableInClassList("ua-green", listening);
            serverStatus.EnableInClassList("ua-subtle",
                !listening && string.IsNullOrWhiteSpace(error));
            serverStatus.EnableInClassList("ua-amber",
                !listening && !string.IsNullOrWhiteSpace(error));
            if (serverError != null)
            {
                serverError.text = error;
                serverError.style.display = string.IsNullOrWhiteSpace(error) ?
                    DisplayStyle.None : DisplayStyle.Flex;
            }
            if (serverAction != null)
                serverAction.text = listening ? "Stop server" : "Start server";
            if (portField != null)
            {
                portField.SetEnabled(!listening);
                if (listening && portField.value != WorkspaceMcpService.Port)
                    portField.SetValueWithoutNotify(WorkspaceMcpService.Port);
            }
            if (endpointField != null &&
                endpointField.value != WorkspaceMcpService.Endpoint)
                endpointField.SetValueWithoutNotify(WorkspaceMcpService.Endpoint);
            if (clientPresenceStatus != null)
                clientPresenceStatus.text =
                    WorkspaceExternalAgentClientPresence.DisplayStatus;
            if (remoteState != null)
            {
                remoteState.text = WorkspaceMcpRemoteAccess.Status;
                var url = WorkspaceMcpRemoteAccess.PublicEndpoint;
                if (remoteEndpoint != null)
                    remoteEndpoint.text = string.IsNullOrEmpty(url) ?
                        "No verified public URL" : url;
                if (remoteCopy != null)
                    remoteCopy.SetEnabled(!string.IsNullOrEmpty(url));
                var active = WorkspaceMcpRemoteAccess.ActiveId != null;
                if (remoteAction != null)
                {
                    remoteAction.text = active ? "Disconnect" : "Connect";
                    remoteAction.SetEnabled(active ||
                        WorkspaceMcpQuickConnect.CanStart(SelectedRemote, out _));
                }
                if (remoteReason != null)
                {
                    remoteReason.text = active ? "" :
                        WorkspaceMcpQuickConnect.CanStart(SelectedRemote, out var why) ?
                        "Ready — Local MCP will start automatically if needed." : why;
                }
            }

        }

        // Standalone MCP tab; Agent-specific setup is elsewhere.
        internal VisualElement Build(bool embedded = false)
        {
            root = new VisualElement();
            root.AddToClassList("ua-page");
            root.AddToClassList("ua-mcp-page");
            root.style.flexGrow = embedded ? 0 : 1;
            root.style.minHeight = 0;
            root.style.minWidth = 0;
            // Agent already provides page gutters. Do not nest another 16 px
            // of page padding inside the shared Agent scroller.
            if (embedded)
            {
                root.style.paddingLeft = 0;
                root.style.paddingRight = 0;
                root.style.paddingTop = 0;
                root.style.paddingBottom = 0;
            }
            content = new VisualElement();
            content.style.minWidth = 0;
            content.style.paddingTop = embedded ? 8 : 14;
            content.style.paddingLeft = embedded ? 0 : 18;
            content.style.paddingRight = embedded ? 0 : 18;
            content.style.paddingBottom = 18;
            if (embedded)
                root.Add(content);
            else
            {
                var scroll = new ScrollView(ScrollViewMode.Vertical);
                pageScroll = scroll;
                scroll.AddToClassList("ua-scroll");
                scroll.style.flexGrow = 1;
                scroll.Add(content);
                root.Add(scroll);
            }
            portDraft = WorkspaceMcpService.Port;
            Render();
            return root;
        }

        private void Render()
        {
            if (content == null) return;
            // Connection controls frequently rerender after actions. Keep the
            // current reader position rather than jumping back to the header.
            var scroll = pageScroll;
            var offset = scroll != null ? scroll.scrollOffset.y : 0f;
            content.Clear();
            serverStatus = null;
            serverError = null;
            clientPresenceStatus = null;
            portField = null;
            endpointField = null;
            serverAction = null;
            remoteState = null;
            remoteEndpoint = null;
            remoteReason = null;
            remoteAction = null;
            remoteCopy = null;
            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.Add(Title("MCP Connections", "ua-section-title"));
            if (openAgentCliSetup != null)
                header.Add(Button("Agent Setup", openAgentCliSetup));
            content.Add(header);
            content.Add(Title(
                "Choose a connection method, then Connect. Local MCP, credentials " +
                "and tunnel verification are managed together.",
                "ua-small"));
            if (!string.IsNullOrWhiteSpace(notice))
            {
                var message = Card();
                message.Add(Title(notice, "ua-small"));
                content.Add(message);
            }

            content.Add(BuildRemoteAccess());

            var advanced = new Foldout { text = "Advanced · Local MCP and client permissions",
                value = advancedOpen };
            advanced.AddToClassList("ua-agent-advanced");
            advanced.RegisterValueChangedCallback(evt => advancedOpen = evt.newValue);
            var technical = Card();
            technical.Add(Title("Protocol and local listener settings", "ua-rail-heading"));

            var server = Card();
            var heading = Row();
            heading.style.justifyContent = Justify.SpaceBetween;
            heading.Add(Title("MCP Server", "ua-section-title"));
            serverStatus = Title(WorkspaceMcpService.Running ? "Listening" : "Stopped",
                WorkspaceMcpService.Running ? "ua-green" : "ua-subtle");
            heading.Add(serverStatus);
            server.Add(heading);
            serverError = Title("", "ua-amber");
            server.Add(serverError);
            server.Add(Title("Local Streamable HTTP endpoint. " +
                "Listening does not mean an external AI Agent is connected.", "ua-small"));
            var clientStatus = Card();
            clientStatus.Add(Title("External Agent presence", "ua-rail-heading"));
            clientPresenceStatus = Title(
                WorkspaceExternalAgentClientPresence.DisplayStatus, "ua-small");
            clientStatus.Add(clientPresenceStatus);
            clientStatus.Add(Title("An authenticated executor must register and poll. " +
                "Recent presence does not prove a model has replied.", "ua-subtle"));

            portField = new IntegerField("Local port") { value = portDraft };
            portField.AddToClassList("ua-labeled-input");
            portField.style.marginTop = 10;
            portField.style.marginBottom = 8;
            portField.RegisterValueChangedCallback(evt => portDraft = evt.newValue);
            technical.Add(portField);
            server.Add(Title("Endpoint (saved port)", "ua-rail-heading"));
            endpointField = new TextField { value = WorkspaceMcpService.Endpoint };
            endpointField.isReadOnly = true;
            endpointField.tooltip = WorkspaceMcpService.Endpoint;
            endpointField.style.marginBottom = 10;
            server.Add(endpointField);

            var actions = Row();
            actions.AddToClassList("ua-mcp-actions");
            serverAction = Button("", ToggleServer, true);
            actions.Add(serverAction);
            actions.Add(Button("Copy endpoint", () =>
            {
                EditorGUIUtility.systemCopyBuffer = WorkspaceMcpService.Endpoint;
                notice = "Endpoint copied to clipboard.";
                Render();
            }));
            actions.Add(Button("Refresh results", () =>
            {
                notice = "";
                Render();
            }));
            server.Add(actions);

            advanced.Add(server);

            advanced.Add(BuildClientAccess());
            advanced.Add(clientStatus);
            var permissionsOverview = Card();
            permissionsOverview.Add(Title("Tools & Permissions", "ua-section-title"));
            permissionsOverview.Add(Title(
                "Tool-only client: restricted Unity tools, no Agent turns. " +
                "Executor client: must be explicitly authorized and selected " +
                "to poll Agent turns. Unity Editor/gameplay actions remain " +
                "subject to their existing command and module checks.", "ua-small"));
            permissionsOverview.Add(Title(
                "No direct gameplay/Editor command tools are exposed by this MCP " +
                "server. Modules require separate authorized Task executors.",
                "ua-subtle"));
            advanced.Add(permissionsOverview);

            var setup = Card();
            setup.Add(Title("Connect an external Agent", "ua-section-title"));
            setup.Add(Title("1. Add an authorized Tool Client or Agent Executor " +
                "below. The new bearer credential is copied once.", "ua-small"));
            setup.Add(Title("2. Local clients can use 127.0.0.1. Remote clients " +
                "need a supported secure tunnel or authenticated HTTPS gateway " +
                "that can reach this MCP server.", "ua-small"));
            setup.Add(Title("3. To handle Workspace Chat/Tasks, the client must " +
                "register, poll for pending turns, claim each turn once, and " +
                "complete it with the matching claim ID. MCP tool discovery " +
                "alone does not start automatic polling.", "ua-small"));
            setup.Add(Title("4. Select External Agent (MCP), verify an external " +
                "client round-trip, then try a read-only Chat/Task. A matching " +
                "reply confirms handoff, not the AI model's identity.", "ua-small"));
            setup.Add(Button("Copy client instructions (no token)", () =>
            {
                EditorGUIUtility.systemCopyBuffer =
                    "Connect an MCP-capable client or Agent runtime to Unity AI " +
                    "Workspace at " + WorkspaceMcpService.Endpoint + ".\n" +
                    "Use your own authorized client bearer token created in the " +
                    "MCP Connections page " +
                    "as an Authorization: Bearer header. Never include the token " +
                    "in chat prompts, logs or source control.\n" +
                    "This URL is loopback only. Remote clients need an explicitly " +
                    "configured secure tunnel or authenticated HTTPS gateway.\n" +
                    "To process Workspace Chat/Tasks, call " +
                    "workspace_agent_client_register with " +
                    "{clientName: your-client-name, supportsTurnPolling: true}. " +
                    "Poll workspace_agent_turn_list periodically. For each " +
                    "pending turn, call workspace_agent_turn_claim once, " +
                    "process the prompt through your chosen Agent, and call " +
                    "workspace_agent_turn_complete with matching identifiers " +
                    "and the one-time claimId. Never replay an uncertain turn.\n" +
                    "A one-time MCP connection or chat message does not provide " +
                    "continuous polling. Use a client-side runner if needed. " +
                    "In Unity, select External Agent (MCP) and verify the " +
                    "external client before testing read-only Chat/Tasks.";
                notice = "Setup instructions copied. Bearer token was not included.";
                Render();
            }));
            advanced.Add(setup);

            var tools = Card();
            tools.Add(Title("Available tools", "ua-section-title"));
            tools.Add(Title("Agent provider: workspace_agent_client_register, " +
                "workspace_agent_turn_list, workspace_agent_turn_claim, " +
                "workspace_agent_turn_status, workspace_agent_turn_complete.", "ua-small"));
            tools.Add(Title(
                "The external Agent must poll and claim a turn. The same Task " +
                "Coordinator handles Codex and MCP; there is no separate MCP Task type.",
                "ua-small"));
            tools.Add(Title("Workspace read-only: workspace_info, " +
                "workspace_modules, workspace_knowledge_status.", "ua-small"));

            tools.Add(Title("Art, Optimization and other custom Modules do not " +
                "gain MCP tools automatically. An executor and explicit permission " +
                "registration are still required.", "ua-subtle"));
            advanced.Add(technical);
            advanced.Add(tools);
            content.Add(advanced);
            WorkspaceTypography.ApplyTree(content);
            RefreshStatus();
            var version = ++scrollVersion;
            if (scroll != null)
                scroll.schedule.Execute(() =>
                {
                    if (version == scrollVersion && scroll == pageScroll &&
                        scroll.panel != null)
                        scroll.scrollOffset = new Vector2(0f,
                            Mathf.Min(offset, scroll.verticalScroller.highValue));
                }).ExecuteLater(35);
        }

        private VisualElement BuildRemoteAccess()
        {
            var card = Card();
            card.Add(Title("Remote MCP", "ua-section-title"));
            var adapters = WorkspaceMcpRemoteAccess.Available.ToList();
            var activeId = WorkspaceMcpRemoteAccess.ActiveId;
            var chosen = string.IsNullOrEmpty(activeId) ? SelectedRemote : activeId;
            var names = adapters.Select(a => a.DisplayName).ToList();
            var selectedIndex = adapters.FindIndex(a => a.Id == chosen);
            if (selectedIndex < 0) selectedIndex = 0;
            if (adapters.Count == 0)
            {
                card.Add(Title("No remote transport is installed.", "ua-amber"));
                return card;
            }

            var picker = new PopupField<string>(
                "Connection method", names, selectedIndex);
            picker.style.minWidth = 0;
            picker.style.marginBottom = 10;
            picker.SetEnabled(string.IsNullOrEmpty(activeId));
            picker.RegisterValueChangedCallback(evt =>
            {
                var index = names.IndexOf(evt.newValue);
                if (index < 0 || WorkspaceMcpRemoteAccess.ActiveId != null) return;
                SelectedRemote = adapters[index].Id;
                remoteAdvancedOpen = false;
                notice = "";
                Render();
            });
            card.Add(picker);

            var provider = adapters[selectedIndex];
            if (chosen == WorkspaceCloudflareMcpRemoteAdapter.AdapterId)
                card.Add(Title("Cloudflare Quick Tunnel · temporary HTTPS URL, " +
                    "no Cloudflare account needed. Development/testing only; " +
                    "no SSE and URL changes on reconnect.", "ua-small"));
            else if (chosen == WorkspaceCloudflareNamedMcpRemoteAdapter.AdapterId)
                card.Add(Title("Cloudflare Named Tunnel · stable HTTPS hostname. " +
                    "Requires an existing Cloudflare domain, named tunnel and " +
                    "local cloudflared config.yml. The same URL works after reconnect.", "ua-small"));
            else
                card.Add(Title("ngrok · use your existing ngrok CLI account " +
                    "and optionally a reserved HTTPS hostname.", "ua-small"));

            remoteState = Title(WorkspaceMcpRemoteAccess.Status, "ua-small");
            card.Add(remoteState);
            remoteReason = Title("", "ua-subtle");
            card.Add(remoteReason);
            if ((chosen == WorkspaceCloudflareMcpRemoteAdapter.AdapterId ||
                 chosen == WorkspaceCloudflareNamedMcpRemoteAdapter.AdapterId) &&
                string.IsNullOrWhiteSpace(
                    WorkspaceCloudflareMcpRemoteAdapter.FindExecutable()))
            {
                card.Add(Button("Install cloudflared · official guide", () =>
                    Application.OpenURL("https://developers.cloudflare.com/tunnel/downloads/")));
                card.Add(Title(
                    "Install cloudflared to use Cloudflare transport. Quick Tunnel " +
                    "needs no account; Named Tunnel needs an existing domain and config. " +
                    "Choose Browse in Advanced if the executable is already installed.",
                    "ua-subtle"));
            }
            card.Add(Title("MCP connection URL", "ua-rail-heading"));
            remoteEndpoint = Title("No verified public URL", "ua-agent-provider-title");
            remoteEndpoint.style.whiteSpace = WhiteSpace.Normal;
            remoteEndpoint.style.minWidth = 0;
            card.Add(remoteEndpoint);

            var controls = Row();
            remoteAction = Button("", () =>
            {
                if (WorkspaceMcpRemoteAccess.ActiveId != null)
                {
                    WorkspaceDialog.Confirm(root, "Disconnect Remote MCP?",
                        "Close the public tunnel, but keep Local MCP and client " +
                        "permissions unchanged.", "Disconnect",
                        () => Run(WorkspaceMcpRemoteAccess.Stop,
                            "Remote tunnel disconnected."), "Cancel", true);
                    return;
                }
                var current = WorkspaceMcpRemoteAccess.Available
                    .FirstOrDefault(a => a.Id == SelectedRemote);
                var display = current == null ? "Selected transport" :
                    current.DisplayName;
                WorkspaceDialog.Confirm(root, "Connect Remote MCP via " +
                    display + "?",
                    "This publishes your local MCP endpoint over HTTPS. " +
                    "Only clients with a dedicated bearer token are authorized. " +
                    "OAuth-based cloud sign-in is not implemented. " +
                    "Continue with " + display + "?",
                    "Connect", () => RunQuickConnect(), "Cancel", true);
            }, true);
            controls.Add(remoteAction);
            remoteCopy = Button("Copy URL", () =>
            {
                var url = WorkspaceMcpRemoteAccess.PublicEndpoint;
                if (string.IsNullOrWhiteSpace(url)) return;
                EditorGUIUtility.systemCopyBuffer = url;
                notice = "Verified HTTPS URL copied.";
                Render();
            });
            controls.Add(remoteCopy);
            card.Add(controls);

            if (!string.IsNullOrWhiteSpace(quickAccessToken))
            {
                var credential = Card();
                credential.Add(Title("Access token (new read-only client)",
                    "ua-rail-heading"));
                credential.Add(Title(
                    "Copy and save this credential in the MCP client's secure " +
                    "settings. The token is never logged or stored in source. " +
                    "Closing the page clears it from this UI.",
                    "ua-small"));
                credential.Add(Button("Copy access token", () =>
                {
                    EditorGUIUtility.systemCopyBuffer = quickAccessToken;
                    notice = "Restricted client token copied.";
                    Render();
                }));
                card.Add(credential);
            }
            else
            {
                card.Add(Title("Use an existing saved client token, or generate a " +
                    "new read-only credential for your MCP client.", "ua-subtle"));
                card.Add(Button("Create client token", CreateQuickToken));
            }

            var settings = new Foldout
            {
                text = "Advanced · " + provider.DisplayName + " settings",
                value = remoteAdvancedOpen
            };
            settings.AddToClassList("ua-agent-advanced");
            settings.RegisterValueChangedCallback(evt =>
                remoteAdvancedOpen = evt.newValue);
            var isCloudflare = chosen == WorkspaceCloudflareMcpRemoteAdapter.AdapterId ||
                chosen == WorkspaceCloudflareNamedMcpRemoteAdapter.AdapterId;
            var path = new TextField(isCloudflare ?
                "cloudflared executable" : "ngrok executable")
            {
                value = isCloudflare ?
                    WorkspaceCloudflareMcpRemoteAdapter.FindExecutable() :
                    WorkspaceNgrokMcpRemoteAdapter.FindExecutable(),
                isDelayed = true
            };
            path.AddToClassList("ua-labeled-input");
            path.style.minWidth = 0;
            path.RegisterValueChangedCallback(evt =>
            {
                if (isCloudflare)
                    WorkspaceCloudflareMcpRemoteAdapter.ExecutablePath = evt.newValue;
                else
                    WorkspaceNgrokMcpRemoteAdapter.ExecutablePath = evt.newValue;
            });
            settings.Add(path);
            var fileActions = Row();
            fileActions.Add(Button("Detect", () =>
            {
                var binary = isCloudflare ?
                    WorkspaceCloudflareMcpRemoteAdapter.FindExecutable() :
                    WorkspaceNgrokMcpRemoteAdapter.FindExecutable();
                notice = string.IsNullOrEmpty(binary) ?
                    "Executable not detected. Install or browse to it." :
                    "Executable detected.";
                Render();
            }));
            fileActions.Add(Button("Browse...", () =>
            {
                var selected = EditorUtility.OpenFilePanel(
                    isCloudflare ? "Select cloudflared" : "Select ngrok",
                    "", "");
                if (string.IsNullOrWhiteSpace(selected)) return;
                if (isCloudflare)
                    WorkspaceCloudflareMcpRemoteAdapter.ExecutablePath = selected;
                else
                    WorkspaceNgrokMcpRemoteAdapter.ExecutablePath = selected;
                Render();
            }));
            settings.Add(fileActions);
            if (chosen == WorkspaceCloudflareNamedMcpRemoteAdapter.AdapterId)
            {
                settings.Add(Title("Reuse an existing locally-managed Cloudflare " +
                    "Tunnel, not Quick Tunnel. Configure your Cloudflare DNS/hostname " +
                    "and ingress first; credentials stay with cloudflared.", "ua-small"));
                var config = new TextField("Existing cloudflared config.yml")
                {
                    value = WorkspaceCloudflareNamedMcpRemoteAdapter.ConfigPath,
                    isDelayed = true
                };
                config.AddToClassList("ua-labeled-input");
                config.style.minWidth = 0;
                config.RegisterValueChangedCallback(evt =>
                    WorkspaceCloudflareNamedMcpRemoteAdapter.ConfigPath = evt.newValue);
                settings.Add(config);
                settings.Add(Button("Browse config...", () =>
                {
                    var selected = EditorUtility.OpenFilePanel(
                        "Select cloudflared config.yml", "", "yml,yaml");
                    if (string.IsNullOrWhiteSpace(selected)) return;
                    WorkspaceCloudflareNamedMcpRemoteAdapter.ConfigPath = selected;
                    config.SetValueWithoutNotify(selected);
                }));
                var tunnel = new TextField("Existing tunnel name or UUID")
                {
                    value = WorkspaceCloudflareNamedMcpRemoteAdapter.TunnelName,
                    isDelayed = true
                };
                tunnel.AddToClassList("ua-labeled-input");
                tunnel.style.minWidth = 0;
                tunnel.RegisterValueChangedCallback(evt =>
                    WorkspaceCloudflareNamedMcpRemoteAdapter.TunnelName = evt.newValue);
                settings.Add(tunnel);
                var host = new TextField("Stable public HTTPS origin")
                {
                    value = WorkspaceCloudflareNamedMcpRemoteAdapter.PublicOrigin,
                    isDelayed = true
                };
                host.AddToClassList("ua-labeled-input");
                host.style.minWidth = 0;
                host.RegisterValueChangedCallback(evt =>
                    WorkspaceCloudflareNamedMcpRemoteAdapter.PublicOrigin = evt.newValue);
                settings.Add(host);
                settings.Add(Title("Example: https://mcp.example.com. " +
                    "Your config ingress must forward that hostname to " +
                    "http://127.0.0.1:" + WorkspaceMcpService.Port +
                    "; Workspace uses its /mcp route. No tunnel token is stored here.",
                    "ua-subtle"));
                settings.Add(Button("Cloudflare Named Tunnel setup guide", () =>
                    Application.OpenURL(
                        "https://developers.cloudflare.com/tunnel/features/locally-managed-tunnels/create-local-tunnel/")));
            }
            else if (isCloudflare)
            {
                settings.Add(Title("Quick Tunnel requires cloudflared installed, " +
                    "but no account, domain, or token. It creates a new random " +
                    "trycloudflare.com address each time.", "ua-subtle"));
                settings.Add(Button("Cloudflare install guide", () =>
                    Application.OpenURL(
                        "https://developers.cloudflare.com/tunnel/downloads/")));
            }
            else
            {
                var reserved = new TextField("Reserved HTTPS hostname (optional)")
                {
                    value = WorkspaceNgrokMcpRemoteAdapter.PreferredUrl,
                    isDelayed = true
                };
                reserved.AddToClassList("ua-labeled-input");
                reserved.RegisterValueChangedCallback(evt =>
                {
                    try { WorkspaceNgrokMcpRemoteAdapter.PreferredUrl = evt.newValue; }
                    catch (Exception ex)
                    {
                        notice = ex.Message;
                        reserved.SetValueWithoutNotify(
                            WorkspaceNgrokMcpRemoteAdapter.PreferredUrl);
                    }
                });
                settings.Add(reserved);
                settings.Add(Title(
                    "ngrok needs a one-time account authentication in its CLI. " +
                    "Its auth token is never entered into Workspace.",
                    "ua-subtle"));
            }
            card.Add(settings);
            card.Add(Title(
                "Security: each external client needs its own bearer token. " +
                "This does not add OAuth login or grant Editor write access. " +
                "The tunnel stops on domain reload or Unity exit.",
                "ua-subtle"));
            return card;
        }

        private void RunQuickConnect()
        {
            try
            {
                var selected = SelectedRemote;
                var token = WorkspaceMcpQuickConnect.Start(selected);
                var transport = WorkspaceMcpRemoteAccess.Available
                    .FirstOrDefault(a => a.Id == selected);
                var label = transport == null ? "Remote MCP" : transport.DisplayName;
                if (!string.IsNullOrEmpty(token))
                {
                    quickAccessToken = token;
                    EditorGUIUtility.systemCopyBuffer = token;
                    notice = label + " started. New limited token copied. " +
                        "Save it before copying the verified URL.";
                }
                else
                    notice = label + " started. Save or create a client " +
                        "token. HTTPS verification is in progress.";
                portDraft = WorkspaceMcpService.Port;
            }
            catch (Exception ex)
            {
                notice = "Connection failed: " + ex.Message;
            }
            Render();
        }

        private void CreateQuickToken()
        {
            try
            {
                quickAccessToken = WorkspaceMcpClientRegistry.Create(
                    "Remote MCP Tool Client", false);
                EditorGUIUtility.systemCopyBuffer = quickAccessToken;
                notice = "New restricted client token copied. Save it securely.";
            }
            catch (Exception ex)
            {
                notice = ex.Message;
            }
            Render();
        }

        private VisualElement BuildClientAccess()
        {
            var access = Card();
            access.Add(Title("Authorized MCP clients", "ua-section-title"));
            access.Add(Title(
                "Tool clients can use permitted MCP tools without becoming the Active " +
                "Agent. Agent Executor clients additionally require turn permissions, " +
                "explicit executor selection, registration and polling. " +
                "Only executors can receive Workspace Chat/Task turns.", "ua-small"));
            access.Add(Title(WorkspaceAgentUiState.McpAccessSummary, "ua-subtle"));

            var entry = new TextField("Client label") { value = newClientName };
            entry.AddToClassList("ua-labeled-input");
            entry.textEdition.placeholder = "Client name";
            entry.RegisterValueChangedCallback(evt => newClientName = evt.newValue);
            entry.style.marginBottom = 8;
            access.Add(entry);
            var actions = Row();
            actions.Add(Button("Add Tool Client", () => CreateClient(false)));
            actions.Add(Button("Add Agent Executor", () => CreateClient(true)));
            access.Add(actions);
            access.Add(Title(
                "New credentials are copied to the clipboard once. Only their " +
                "hashes are stored; they cannot be shown again. Protect the " +
                "clipboard and do not paste credentials into prompts.",
                "ua-subtle"));

            var selected = WorkspaceMcpClientRegistry.SelectedExecutorId;
            var selection = Card();
            selection.Add(Title("ACTIVE AGENT EXECUTOR", "ua-rail-heading"));
            selection.Add(Title(string.IsNullOrEmpty(selected) ?
                "None selected · external Chat/Tasks disabled" :
                WorkspaceMcpClientRegistry.Clients
                    .Where(c => c.id == selected && !c.revoked)
                    .Select(c => c.name)
                    .FirstOrDefault() ?? "Unrecognized client",
                "ua-agent-provider-title"));
            selection.Add(Title("A connected tool-only client never becomes " +
                "an Agent executor. Polling is not a verified AI answer.", "ua-small"));
            if (!string.IsNullOrEmpty(selected))
                selection.Add(Button("Clear Agent executor", () =>
                    WorkspaceDialog.Confirm(root, "Disable external Agent turns?",
                        "No external client will receive future Workspace turns. " +
                        "Existing active turns must finish or be reviewed before switching.",
                        "Clear executor", () => Run(
                            () => WorkspaceMcpClientRegistry.SelectExecutor(""),
                            "No external executor selected."), "Cancel", true)));
            access.Add(selection);
            foreach (var client in WorkspaceMcpClientRegistry.Clients)
            {
                var card = Card();
                card.Add(Title(client.name, "ua-rail-heading"));
                card.Add(Title((client.allowAgentTurns ?
                    "Agent Executor · turn-capable" : "Tool Client · restricted tools") +
                    (client.revoked ? " · Revoked" :
                    selected == client.id ? " · Selected for Tasks" :
                    " · " + WorkspaceExternalAgentClientPresence.StatusFor(client.id)),
                    "ua-small"));
                if (client.revoked)
                {
                    var id = client.id;
                    card.Add(Button("Forget revoked entry", () =>
                        Run(() => WorkspaceMcpClientRegistry.ForgetRevoked(id),
                            "Revoked client record cleared.")));
                }
                else
                {
                    var controls = Row();
                    if (client.allowAgentTurns && selected != client.id)
                    {
                        var clientId = client.id;
                        controls.Add(Button("Use for Tasks", () => Run(
                            () => WorkspaceMcpClientRegistry.SelectExecutor(clientId),
                            "Selected executor updated. Existing pending work is never reassigned.")));
                    }
                    var id = client.id;
                    controls.Add(Button("Revoke access", () =>
                        WorkspaceDialog.Confirm(root, "Revoke MCP client?",
                            "Revoke " + client.name +
                            "? Its token will stop working. If it owns a pending " +
                            "turn, the outcome becomes uncertain and is not retried.",
                            "Revoke", () => Run(
                                () => WorkspaceMcpClientRegistry.Revoke(id),
                                "Client access revoked."), "Cancel", true)));
                    card.Add(controls);
                }
                access.Add(card);
            }
            return access;
        }

        private void CreateClient(bool allowAgentTurns)
        {
            try
            {
                var token = WorkspaceMcpClientRegistry.Create(
                    newClientName, allowAgentTurns);
                EditorGUIUtility.systemCopyBuffer = token;
                newClientName = "";
                notice = "New " + (allowAgentTurns ? "executor" : "read-only") +
                    " client token copied once. Save it in your client " +
                    "credential store; it will not be shown again.";
            }
            catch (Exception ex)
            {
                notice = ex.Message;
            }
            Render();
        }

        private void ToggleServer()
        {
            if (WorkspaceMcpService.Running)
            {
                WorkspaceDialog.Confirm(root, "Stop MCP server?",
                    "Existing external client requests will lose their connection. " +
                    "Pending Agent turns may have unknown outcomes. Stop the listener?",
                    "Stop server", () => Run(() => WorkspaceMcpService.Stop(),
                        "MCP listener stopped."), "Cancel", true);
                return;
            }
            Run(() =>
            {
                if (portDraft < 1024 || portDraft > 65535)
                    throw new InvalidOperationException("Port must be 1024–65535.");
                WorkspaceMcpService.Port = portDraft;
                WorkspaceMcpService.Start();
            }, "MCP listener started.");
        }

        private void Run(Action action, string success)
        {
            try
            {
                action();
                notice = success;
                portDraft = WorkspaceMcpService.Port;
            }
            catch (Exception ex) { notice = ex.Message; }
            Render();
        }

        private static VisualElement Card()
        {
            var element = new VisualElement();
            element.AddToClassList("ua-card");
            element.style.marginRight = 0;
            element.style.minWidth = 0;
            return element;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            return row;
        }

        private static Label Title(string text, string css) =>
            WorkspaceTaskDashboard.StyledLabel(text, css);

        private static Button Button(string title, Action callback, bool primary = false)
        {
            var button = WorkspaceTaskDashboard.ActionButton(title, callback, primary);
            button.style.marginRight = 9;
            button.style.marginBottom = 8;
            return button;
        }
    }
}
