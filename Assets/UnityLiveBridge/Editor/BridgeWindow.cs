using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityLiveBridge.Editor
{
    /// <summary>Local scope, connection instructions, proposal review and recovery controls.</summary>
    internal sealed class BridgeWindow : EditorWindow
    {
        private Vector2 scroll;
        [SerializeField] private Vector2 historyScroll, detailScroll, diagnosticScroll;
        [SerializeField] private bool showHistory = true, showDiagnostics;
        [SerializeField] private string historySearch = "";
        [SerializeField] private float historyHeight = 180;
        private ProposalList history;
        private double nextHistoryRefresh;
        private string selectedProposal;
        private string message;
        private bool showFolders;
        private bool showDiff;
        [MenuItem("Tools/Unity Live Bridge/Open")]
        public static void Open() { GetWindow<BridgeWindow>("Unity Live Bridge").minSize = new Vector2(440, 420); }
        private void OnInspectorUpdate() { Repaint(); }
        private void OnGUI()
        {
            var settings = BridgeSettings.instance;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label(BridgeMetadata.DisplayName.ToUpperInvariant() + " " + BridgeMetadata.Version, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("ChatGPT → MCP → Unity Editor. Install once, then change code/config/scene properties in the allowed folders. This window does not contain a separate AI chat or call a model API.", MessageType.Info);
            GUILayout.Label(BridgeHost.Running ? "Editor bridge: running · loopback port " + BridgeHost.Port : "Editor bridge: stopped", EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(BridgeHost.LastError)) EditorGUILayout.HelpBox(BridgeHost.LastError, MessageType.Error);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(BridgeSetup.Busy || BridgeDiagnostics.Busy))
                if (GUILayout.Button(BridgeSetup.Failed ? "Retry Start" : "Start Editor Bridge", GUILayout.Height(34))) Try(() => { SaveSettings(); BridgeSetup.Start(); });
            if (GUILayout.Button(BridgeSetup.Busy ? "Cancel Setup" : "Stop Editor Bridge", GUILayout.Height(34))) BridgeSetup.Stop();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space();
            GUILayout.Label(BridgeSetup.Status, EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(BridgeSetup.Detail, BridgeSetup.Failed ? MessageType.Error : MessageType.Info);
            if (BridgeSetup.Busy)
            {
                Rect progressRect = EditorGUILayout.GetControlRect(false, 20);
                EditorGUI.ProgressBar(progressRect, BridgeSetup.Progress, "Setting up...");
            }
            if (BridgeSetup.Ready)
            {
                if (BridgeSetup.NeedsEndpointAcknowledgement)
                {
                    EditorGUILayout.HelpBox("Confirm that the ChatGPT plugin uses the current connection URL. Quick Tunnel hostnames can change after restart or automatic recovery. Copying the URL does not update ChatGPT.", MessageType.Warning);
                    if (!string.IsNullOrEmpty(settings.previousPublicBaseUrl))
                        GUILayout.Label("Previous endpoint: " + settings.previousPublicBaseUrl + " | Changed UTC: " + settings.endpointChangedUtc, EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("I updated the ChatGPT plugin URL")) BridgeSetup.AcknowledgeEndpoint();
                }
                GUILayout.Label("HTTPS: " + BridgeSetup.PublicUrl, EditorStyles.wordWrappedMiniLabel);
                if (BridgeMcp.LastExternalCallUtc != default(DateTime))
                    EditorGUILayout.HelpBox("Received an MCP client call at " + BridgeMcp.LastExternalCallUtc.ToLocalTime().ToString("HH:mm:ss") + ".", MessageType.Info);
                else EditorGUILayout.HelpBox("Add the plugin in ChatGPT and request project information. No external tool call received yet.", MessageType.None);
            }
            using (new EditorGUI.DisabledScope(!BridgeSetup.Ready))
                if (GUILayout.Button("Copy ChatGPT Connection URL", GUILayout.Height(28))) { EditorGUIUtility.systemCopyBuffer = BridgeSetup.PrivateUrl; message = "Private URL copied. Paste it into the plugin connection form."; }
            using (new EditorGUI.DisabledScope(BridgeSetup.Busy || BridgeDiagnostics.Busy))
                if (GUILayout.Button("Diagnose Connection", GUILayout.Height(30))) Try(BridgeDiagnostics.Start);
            if (BridgeDiagnostics.Busy && GUILayout.Button("Cancel Diagnosis")) BridgeDiagnostics.Cancel();
            showDiagnostics = EditorGUILayout.Foldout(showDiagnostics, "Diagnostics and Request Log", true);
            if (showDiagnostics)
            {
                diagnosticScroll = EditorGUILayout.BeginScrollView(diagnosticScroll, GUILayout.Height(180));
                EditorGUILayout.HelpBox(string.IsNullOrEmpty(BridgeDiagnostics.Report) ? "No diagnostic report yet." : BridgeDiagnostics.Report, MessageType.None);
                EditorGUILayout.HelpBox(BridgeHost.TrafficReport, MessageType.None);
                EditorGUILayout.EndScrollView();
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Copy Diagnostic Report")) EditorGUIUtility.systemCopyBuffer = BridgeDiagnostics.Report + "\n" + BridgeHost.TrafficReport;
                if (GUILayout.Button("Clear Request Log")) BridgeHost.ClearTraffic();
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Open ChatGPT Plugins")) Application.OpenURL(BridgeMetadata.ChatGPTPluginsUrl);
            if (BridgeSetup.Failed && GUILayout.Button("Open Setup Logs")) EditorUtility.RevealInFinder(Path.Combine(BridgePaths.StateRoot, "Setup"));
            if (settings.readRoots.Count == 0 || settings.writeRoots.Count == 0)
                EditorGUILayout.HelpBox("Configure read/write folders under Project Settings and Scope. An empty list grants no file access. Use project-relative paths such as Assets/YourGame.", MessageType.Info);
            showFolders = EditorGUILayout.Foldout(showFolders, "Project Settings and Scope", true);
            if (showFolders)
            {
                settings.directApply = EditorGUILayout.Toggle("Direct apply", settings.directApply);
                settings.allowEditorControls = EditorGUILayout.Toggle("Allow Play / Stop / listed menus", settings.allowEditorControls);
                List("Read folders", settings.readRoots); List("Write folders", settings.writeRoots); List("Exact menu allowlist", settings.allowedMenus);
                EditorGUILayout.Space();
                GUILayout.Label("Connection Settings", EditorStyles.miniBoldLabel);
                using (new EditorGUI.DisabledScope(BridgeSetup.Busy || BridgeSetup.Ready || BridgeHost.Running))
                {
                    settings.useFixedEndpoint = EditorGUILayout.Toggle("Use fixed HTTPS endpoint", settings.useFixedEndpoint);
                    if (settings.useFixedEndpoint)
                    {
                        settings.manageNgrok = EditorGUILayout.Toggle("Run ngrok automatically", settings.manageNgrok);
                        if (settings.manageNgrok)
                        {
                            BridgeNgrok.Token = EditorGUILayout.PasswordField("Authtoken (this session)", BridgeNgrok.Token);
                            EditorGUILayout.HelpBox("Token stays in this Editor session, survives script reload and clears when Unity exits. Leave blank to use ngrok's own saved credentials or NGROK_AUTHTOKEN. Never paste the token into chat.", MessageType.Info);
                            settings.ngrokExecutable = EditorGUILayout.TextField("ngrok executable (or PATH)", settings.ngrokExecutable);
                            if (GUILayout.Button("Select ngrok executable"))
                            {
                                string selected = EditorUtility.OpenFilePanel("Select ngrok", "", "");
                                if (!string.IsNullOrEmpty(selected)) settings.ngrokExecutable = selected;
                            }
                            if (GUILayout.Button("Download ngrok")) Application.OpenURL("https://ngrok.com/download");
                            if (GUILayout.Button("Open ngrok Domains")) Application.OpenURL("https://dashboard.ngrok.com/domains");
                        }
                        settings.fixedBaseUrl = EditorGUILayout.TextField("HTTPS origin", settings.fixedBaseUrl);
                        settings.fixedLocalPort = EditorGUILayout.IntField("Fixed local port", settings.fixedLocalPort);
                    }
                }
                EditorGUILayout.HelpBox("Stop the bridge to change endpoint mode. Enable Run ngrok automatically to let the bridge start/stop your installed ngrok agent. Otherwise route an external tunnel to http://127.0.0.1:<fixed local port>. Both modes require an existing stable domain.", MessageType.Info);
                settings.connectionTimeoutSeconds = EditorGUILayout.IntSlider("Request timeout (seconds)", settings.ConnectionTimeout, 1, 120);
                settings.downloadTimeoutSeconds = EditorGUILayout.IntSlider("Download timeout (seconds)", settings.DownloadTimeout, 10, 600);
                settings.tunnelStartupTimeoutSeconds = EditorGUILayout.IntSlider("Tunnel startup timeout", settings.TunnelStartupTimeout, 10, 300);
                settings.downloadAttempts = EditorGUILayout.IntSlider("Download attempts", settings.DownloadAttempts, 1, 10);
                settings.reconnectAttempts = EditorGUILayout.IntSlider("Reconnect attempts", settings.ReconnectAttempts, 0, 10);
                if (GUILayout.Button("Save Project Settings")) Try(SaveSettings);
            }
            DrawHistory();
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
        private void DrawHistory()
        {
            EditorGUILayout.Space();
            showHistory = EditorGUILayout.Foldout(showHistory, "Changes / Backups", true);
            if (!showHistory) return;
            // Refresh between GUI events, rather than reading every backup on every repaint.
            if (Event.current.type == EventType.Layout && (history == null || EditorApplication.timeSinceStartup >= nextHistoryRefresh))
            {
                try { history = BridgeJournal.List(); }
                catch (Exception error) { message = error.Message; }
                nextHistoryRefresh = EditorApplication.timeSinceStartup + 3;
            }
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            string search = GUILayout.TextField(historySearch, EditorStyles.toolbarSearchField);
            if (search != historySearch) { historySearch = search; historyScroll = Vector2.zero; }
            if (GUILayout.Button("Clear", EditorStyles.toolbarButton, GUILayout.Width(44))) { historySearch = ""; historyScroll = Vector2.zero; GUI.FocusControl(null); }
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(58))) nextHistoryRefresh = 0;
            EditorGUILayout.EndHorizontal();
            historyHeight = EditorGUILayout.Slider("List height", historyHeight, 100, 360);
            GUILayout.Label("Latest 50 records · Search title, status or ID", EditorStyles.miniLabel);
            historyScroll = EditorGUILayout.BeginScrollView(historyScroll, GUILayout.Height(historyHeight));
            int visible = 0;
            if (history != null)
                foreach (var proposal in history.proposals)
                {
                    string searchable = proposal.title + " " + proposal.status + " " + proposal.id;
                    if (searchable.IndexOf(historySearch.Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                    visible++;
                    bool selected = selectedProposal == proposal.id;
                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        string title = (selected ? "▶ " : "") + proposal.title;
                        var style = new GUIStyle(EditorStyles.label) { fontStyle = selected ? FontStyle.Bold : FontStyle.Normal, clipping = TextClipping.Clip };
                        if (GUILayout.Button(new GUIContent(title, proposal.title + "\n" + proposal.id), style, GUILayout.Height(22)))
                        { selectedProposal = proposal.id; detailScroll = Vector2.zero; showDiff = false; }
                        GUILayout.Label(proposal.status + " · " + proposal.changeCount + " changes · " + proposal.createdAt, EditorStyles.miniLabel);
                    }
                }
            if (visible == 0) GUILayout.Label(string.IsNullOrWhiteSpace(historySearch) ? "No changes or backups yet." : "No matching records.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndScrollView();
            GUILayout.Label(visible + " records shown", EditorStyles.miniLabel);
            if (string.IsNullOrEmpty(selectedProposal)) return;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Selected Change", EditorStyles.boldLabel);
            if (GUILayout.Button("Close", GUILayout.Width(52))) selectedProposal = null;
            EditorGUILayout.EndHorizontal();
            if (string.IsNullOrEmpty(selectedProposal)) return;
            detailScroll = EditorGUILayout.BeginScrollView(detailScroll, GUILayout.Height(Mathf.Clamp(position.height * 0.3f, 140, 320)));
            try { DrawProposal(selectedProposal); }
            catch (Exception error) { EditorGUILayout.HelpBox("Could not read this record: " + error.Message, MessageType.Warning); }
            finally { EditorGUILayout.EndScrollView(); }
        }
        private void List(string title, System.Collections.Generic.List<string> values)
        {
            GUILayout.Label(title, EditorStyles.miniBoldLabel);
            for (int i = 0; i < values.Count; i++)
            {
                EditorGUILayout.BeginHorizontal(); values[i] = EditorGUILayout.TextField(values[i]);
                if (GUILayout.Button("−", GUILayout.Width(26))) { values.RemoveAt(i); i--; }
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("Add " + title)) values.Add("");
        }
        private void SaveSettings()
        {
            var settings = BridgeSettings.instance;
            foreach (string root in settings.readRoots) BridgePaths.Normalize(root);
            foreach (string root in settings.writeRoots) BridgePaths.Normalize(root);
            if (settings.useFixedEndpoint) BridgeSetup.ValidateFixedEndpoint();
            settings.Persist();
            message = "Project settings saved.";
        }
        private void DrawProposal(string id)
        {
            var proposal = BridgeJournal.Load(id);
            EditorGUILayout.HelpBox(proposal.title + "\n" + proposal.status + "\n" + (proposal.message ?? ""), MessageType.None);
            EditorGUILayout.BeginHorizontal();
            using (new EditorGUI.DisabledScope(proposal.status != "staged")) if (GUILayout.Button("Apply")) Try(() => { BridgeJournal.Apply(id, true); message = "Applied; check Console after compilation."; });
            using (new EditorGUI.DisabledScope(proposal.status != "applied")) if (GUILayout.Button("Rollback")) Try(() => { BridgeJournal.Rollback(id, true); message = "Rolled back; save modified scenes when ready."; });
            EditorGUILayout.EndHorizontal();
            showDiff = EditorGUILayout.Foldout(showDiff, "Diff preview", true);
            if (showDiff)
            {
                for (int i = 0; i < proposal.changes.Length; i++)
                {
                    var change = proposal.changes[i]; var backup = proposal.backups[i];
                    GUILayout.Label(change.kind == "write_file" ? change.path : change.objectId + " / " + change.propertyPath, EditorStyles.wordWrappedMiniLabel);
                    string before = change.kind == "write_file" ? Encoding.UTF8.GetString(Convert.FromBase64String(backup.bytesBase64)).TrimStart('\ufeff') : backup.oldValue;
                    string after = change.kind == "write_file" ? change.content : change.value;
                    EditorGUILayout.TextArea(Diff(before ?? "", after ?? ""), GUILayout.MinHeight(60));
                }
            }
            if (proposal.status == "applying" || proposal.status == "rolling_back" || proposal.status == "recovery_required")
            {
                EditorGUILayout.HelpBox("An operation was interrupted. Backups are retained. Review them before making further edits; automatic recovery is not claimed.", MessageType.Warning);
                if (GUILayout.Button("Show Backup Record")) EditorUtility.RevealInFinder(BridgePaths.ProposalPath(id));
            }
        }
        private static string Diff(string before, string after)
        {
            string[] oldLines = before.Replace("\r\n", "\n").Split('\n'), newLines = after.Replace("\r\n", "\n").Split('\n');
            int prefix = 0, suffix = 0;
            while (prefix < oldLines.Length && prefix < newLines.Length && oldLines[prefix] == newLines[prefix]) prefix++;
            if (prefix == oldLines.Length && prefix == newLines.Length) return "No content change.";
            while (suffix < oldLines.Length - prefix && suffix < newLines.Length - prefix && oldLines[oldLines.Length - 1 - suffix] == newLines[newLines.Length - 1 - suffix]) suffix++;
            var output = new StringBuilder(); int lines = 0;
            for (int i = Math.Max(0, prefix - 3); i < prefix; i++) { output.AppendLine("  " + oldLines[i]); lines++; }
            for (int i = prefix; i < oldLines.Length - suffix && lines < 300; i++, lines++) output.AppendLine("- " + oldLines[i]);
            for (int i = prefix; i < newLines.Length - suffix && lines < 600; i++, lines++) output.AppendLine("+ " + newLines[i]);
            for (int i = oldLines.Length - suffix; i < Math.Min(oldLines.Length, oldLines.Length - suffix + 3); i++) output.AppendLine("  " + oldLines[i]);
            if (oldLines.Length + newLines.Length - 2 * prefix - 2 * suffix > 600) output.AppendLine("… preview truncated; full proposed contents are retained in the record.");
            return output.ToString();
        }
        private void Try(Action action) { try { action(); nextHistoryRefresh = 0; } catch (Exception error) { message = error.Message; } }
    }
}
