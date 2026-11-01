using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using UnityAIWorkspace.Core.Knowledge;

namespace UnityAIWorkspace.Editor
{
    // UI Toolkit Project Knowledge: view and controls for real persisted data.
    // Pages share visual primitives with Tasks/Chat, never fabricate understanding.
    internal sealed class WorkspaceKnowledgePage
    {
        private readonly Action<string> navigate;
        private readonly WorkspaceProjectMemoryView memoryView = new WorkspaceProjectMemoryView();
        private bool resetScrollOnNextContent;
        private VisualElement root, content, tabs, explorerList, inspector;
        private ScrollView explorerScroll;
        private int explorerListRevision;
        private string activeTab = "overview", query = "", selectedGuid;
        private int visibleCount = 45;
        private string lastStamp;
        private bool analyzing;
        private string analysisNotice;

        internal WorkspaceKnowledgePage(Action<string> navigateTo)
        {
            navigate = navigateTo ?? throw new ArgumentNullException(nameof(navigateTo));
        }

        internal VisualElement Build()
        {
            root = new VisualElement();
            root.AddToClassList("ua-page");
            root.AddToClassList("ua-knowledge-page");
            root.style.flexGrow = 1;
            root.style.minHeight = 0;

            var top = new VisualElement();
            top.AddToClassList("ua-knowledge-header");
            var identity = new VisualElement();
            identity.style.flexGrow = 1;
            identity.style.minWidth = 0;
            identity.Add(WorkspaceTaskDashboard.StyledLabel(
                "Project Knowledge", "ua-section-title"));
            identity.Add(WorkspaceTaskDashboard.StyledLabel(
                Path.GetFileName(Path.GetDirectoryName(Application.dataPath)) +
                " · Shared Project Understanding", "ua-subtle"));
            top.Add(identity);
            var actions = new VisualElement();
            actions.AddToClassList("ua-knowledge-header-actions");
            actions.Add(WorkspaceTaskDashboard.ActionButton("Sync Now", () =>
            {
                WorkspaceKnowledgeInventoryService.RequestSync();
                RenderContent();
            }));
            var analyze = WorkspaceTaskDashboard.ActionButton("Analyze Structure",
                AnalyzeStructure);
            analyze.tooltip = "Refresh bounded structural asset details after synchronizing " +
                "the complete inventory. Does not call AI or claim gameplay verification.";
            analyze.SetEnabled(!analyzing &&
                !EditorApplication.isPlayingOrWillChangePlaymode &&
                !EditorApplication.isCompiling);
            actions.Add(analyze);
            var settings = WorkspaceTaskDashboard.ActionButton("Settings ▾", OpenSettings);
            settings.AddToClassList("ua-knowledge-settings");
            actions.Add(settings);
            top.Add(actions);
            root.Add(top);

            tabs = new VisualElement();
            tabs.AddToClassList("ua-knowledge-tabs");
            root.Add(tabs);
            content = new VisualElement();
            content.AddToClassList("ua-knowledge-content");
            root.Add(content);
            RenderTabs();
            RenderContent();
            WorkspaceTypography.ApplyTree(root);
            return root;
        }

        internal void Tick()
        {
            if (root == null || root.panel == null) return;
            var manifest = WorkspaceKnowledgeInventoryService.Latest;
            var status = (manifest?.revision ?? "none") + "|" +
                WorkspaceKnowledgeInventoryService.Busy + "|" +
                (WorkspaceKnowledgeInventoryService.Processed / 50) + "|" +
                WorkspaceKnowledgeInventoryService.Error + "|" + WorkspaceProjectMemoryService.ChangeStamp;
            if (status == lastStamp) return;
            if (activeTab != "assets" || (manifest?.revision ?? "") !=
                (lastStamp ?? "").Split('|')[0])
                RenderContent();
            lastStamp = status;
        }

        private async void AnalyzeStructure()
        {
            if (analyzing) return;
            analyzing = true;
            analysisNotice = "Synchronizing Inventory and building structural details…";
            RenderContent();
            try
            {
                await WorkspaceKnowledgeReadinessService.EnsureTaskReadyAsync(
                    System.Threading.CancellationToken.None);
                analysisNotice = "Structural details saved. " +
                    "Gameplay meaning still requires source analysis and runtime evidence.";
            }
            catch (Exception ex)
            {
                analysisNotice = "Structural analysis not completed: " + ex.Message;
            }
            finally
            {
                analyzing = false;
                RenderContent();
            }
        }

        private void OpenSettings()
        {
            var anchor = root.Q<Button>(className: "ua-knowledge-settings");
            if (anchor == null) return;
            var menu = new List<WorkspaceMenuItem> {
                WorkspaceMenuItem.Title("KNOWLEDGE SETTINGS"),
                WorkspaceMenuItem.Option(
                    "Auto Sync: " + (WorkspaceKnowledgeInventoryService.AutoSync ? "On" : "Off"),
                    () => {
                        WorkspaceKnowledgeInventoryService.AutoSync =
                            !WorkspaceKnowledgeInventoryService.AutoSync;
                        RenderContent();
                    }, WorkspaceKnowledgeInventoryService.AutoSync),
                WorkspaceMenuItem.Divider(),
                WorkspaceMenuItem.Option("Synchronize inventory now", () =>
                {
                    WorkspaceKnowledgeInventoryService.RequestSync();
                    RenderContent();
                })
            };
            WorkspacePopupMenu.Show(anchor, menu, 260f);
        }

        private void RenderTabs()
        {
            tabs.Clear();
            AddTab("overview", "Overview");
            AddTab("assets", "Explorer");
            AddTab("understanding", "Understanding");
            AddTab("memory", "Knowledge & Experience");
            AddTab("changes", "Changes");
        }

        private void AddTab(string id, string title)
        {
            var button = WorkspaceTaskDashboard.ActionButton(title, () =>
            {
                if (activeTab == id) return;
                activeTab = id;
                resetScrollOnNextContent = true;
                RenderTabs();
                RenderContent();
            });
            button.AddToClassList("ua-knowledge-tab");
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (activeTab == id) button.AddToClassList("ua-knowledge-tab-active");
            tabs.Add(button);
        }

        private void RenderContent()
        {
            if (content == null) return;
            var previousScroll = content.Q<ScrollView>(className: "ua-knowledge-scroll");
            var previousOffset = !resetScrollOnNextContent && previousScroll != null ?
                previousScroll.scrollOffset.y : 0f;
            resetScrollOnNextContent = false;
            content.Clear();
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("ua-knowledge-scroll");
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            var view = new VisualElement();
            view.AddToClassList("ua-knowledge-body");
            scroll.Add(view);
            content.Add(scroll);

            var manifest = WorkspaceKnowledgeInventoryService.Latest;
            if (WorkspaceKnowledgeInventoryService.Busy)
                view.Add(Text("Synchronizing inventory: " +
                    WorkspaceKnowledgeInventoryService.Processed + "/" +
                    WorkspaceKnowledgeInventoryService.Total + " assets…", "ua-knowledge-info"));
            if (!string.IsNullOrWhiteSpace(WorkspaceKnowledgeInventoryService.Error))
                view.Add(Text("Inventory needs attention: " +
                    WorkspaceKnowledgeInventoryService.Error, "ua-amber"));
            if (!string.IsNullOrWhiteSpace(analysisNotice))
                view.Add(Text(analysisNotice, analyzing ? "ua-knowledge-info" :
                    "ua-subtle"));
            if (activeTab == "overview") DrawOverview(view, manifest);
            else if (activeTab == "assets") DrawExplorer(view, manifest);
            else if (activeTab == "understanding") DrawUnderstanding(view, manifest);
            else if (activeTab == "memory") memoryView.Draw(view);
            else DrawChanges(view, manifest);
            WorkspaceTypography.ApplyTree(content);
            // Restoring after layout avoids losing the reader position when a
            // sync/status update rebuilds the Knowledge pane.
            scroll.schedule.Execute(() =>
            {
                if (scroll.panel != null && scroll.parent == content)
                    scroll.scrollOffset = new UnityEngine.Vector2(0f,
                        UnityEngine.Mathf.Min(previousOffset, scroll.verticalScroller.highValue));
            }).ExecuteLater(35);
        }

        private void DrawOverview(VisualElement parent, WorkspaceInventorySnapshot snapshot)
        {
            var top = new VisualElement();
            top.AddToClassList("ua-knowledge-cards");
            top.Add(Card("ASSET INVENTORY", snapshot == null ? "Not indexed" :
                WorkspaceKnowledgeInventoryService.Busy ? "Updating" : "Ready",
                snapshot == null ? "No persisted inventory" :
                    snapshot.assets.Count + " tracked project assets"));
            var index = TryDetails();
            var structureCurrent = WorkspaceKnowledgeReadinessService.StructuralCurrent;
            top.Add(Card("PROJECT UNDERSTANDING",
                index == null ? "Not indexed" :
                    structureCurrent ? "Partial" : "Needs refresh",
                index == null ? "No structural analysis" :
                index.indexedCount + "/" + index.totalCandidates +
                    " detailed asset records · gameplay unverified"));
            parent.Add(top);

            var coverage = Section(parent, "KNOWLEDGE COVERAGE");
            coverage.Add(Row("Asset inventory",
                snapshot == null ? "Missing" : "Saved · " + snapshot.assets.Count + " items"));
            coverage.Add(Row("Scenes, scripts, prefabs",
                index == null ? "Not indexed" :
                !structureCurrent ? "Needs refresh after inventory changes" :
                index.indexedCount + "/" + index.totalCandidates + " representative details"));
            coverage.Add(Row("Gameplay rules", "Not verified by runtime"));
            coverage.Add(Row("Runtime behavior", "Requires Test evidence"));
            if (snapshot != null)
            {
                coverage.Add(Text("Inventory revision: " +
                    Short(snapshot.revision) + " · checked " + snapshot.checkedUtc, "ua-subtle"));
                if (index != null)
                    coverage.Add(Text("Structure revision: " +
                        Short(index.sourceRevision) +
                        (index.truncated ? " · incomplete" : ""), "ua-subtle"));
            }
            var updates = Section(parent, "RECENT PROJECT CHANGES");
            if (snapshot == null)
                updates.Add(Text("Project inventory has not been built.", "ua-subtle"));
            else if (snapshot.changes == null || snapshot.changes.Count == 0)
                updates.Add(Text("No recorded changes since the latest saved baseline. " +
                    "This does not verify gameplay behavior.", "ua-subtle"));
            else
                foreach (var ch in snapshot.changes.Take(6))
                    updates.Add(Row(ch.path, ch.kind));
            parent.Add(Text("Knowledge is automatically checked before supported Tasks. " +
                "Source structure and AI hypotheses are not gameplay proof.", "ua-subtle"));
        }

        private void DrawExplorer(VisualElement parent, WorkspaceInventorySnapshot snapshot)
        {
            var search = new TextField { isDelayed = false };
            search.AddToClassList("ua-task-search");
            search.AddToClassList("ua-knowledge-search");
            search.AddToClassList("ua-workspace-input");
            search.style.width = Length.Percent(100);
            search.style.minWidth = 0;
            search.value = query;
            search.textEdition.placeholder = "Search assets, file paths, or GUID…";
            parent.Add(search);
            var layout = new VisualElement();
            layout.AddToClassList("ua-knowledge-explorer");
            explorerList = new VisualElement();
            explorerList.AddToClassList("ua-knowledge-asset-list");
            explorerScroll = new ScrollView(ScrollViewMode.Vertical);
            explorerScroll.AddToClassList("ua-knowledge-assets-scroll");
            explorerScroll.Add(explorerList);
            inspector = new VisualElement();
            inspector.AddToClassList("ua-knowledge-inspector");
            layout.Add(explorerScroll);
            layout.Add(inspector);
            parent.Add(layout);
            search.RegisterValueChangedCallback(e =>
            {
                query = e.newValue ?? "";
                visibleCount = 45;
                DrawExplorerList(snapshot, true);
            });
            DrawExplorerList(snapshot);
        }

        private void DrawExplorerList(WorkspaceInventorySnapshot snapshot,
            bool resetScroll = false)
        {
            var scroller = explorerScroll;
            var offset = !resetScroll && scroller != null ? scroller.scrollOffset.y : 0f;
            explorerList.Clear();
            if (snapshot == null)
            {
                explorerList.Add(Text("Inventory not ready; choose Sync Now.", "ua-subtle"));
                DrawInspector(null);
                return;
            }
            var matches = snapshot.assets.Where(x =>
                string.IsNullOrWhiteSpace(query) ||
                (x.path ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.guid ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(x => x.path, StringComparer.Ordinal).ToList();
            explorerList.Add(Text("ASSETS · " + matches.Count + " matching",
                "ua-rail-heading"));
            foreach (var a in matches.Take(visibleCount))
            {
                var asset = a;
                var button = WorkspaceTaskDashboard.ActionButton(
                    Path.GetFileName(asset.path), () =>
                    {
                        selectedGuid = asset.guid;
                        DrawExplorerList(snapshot);
                    });
                button.tooltip = asset.path;
                button.AddToClassList("ua-knowledge-asset-item");
                if (selectedGuid == asset.guid)
                    button.AddToClassList("ua-knowledge-asset-selected");
                explorerList.Add(button);
            }
            if (matches.Count > visibleCount)
                explorerList.Add(WorkspaceTaskDashboard.ActionButton(
                    "Show more (" + (matches.Count - visibleCount) + ")", () =>
                    {
                        visibleCount += 45;
                        DrawExplorerList(snapshot);
                    }));
            var active = matches.FirstOrDefault(x => x.guid == selectedGuid);
            if (active == null) active = matches.FirstOrDefault();
            DrawInspector(active);
            var revision = ++explorerListRevision;
            if (scroller != null)
                scroller.schedule.Execute(() =>
                {
                    if (scroller == explorerScroll && revision == explorerListRevision &&
                        scroller.panel != null)
                        scroller.scrollOffset = new Vector2(0f,
                            Mathf.Min(offset, scroller.verticalScroller.highValue));
                }).ExecuteLater(35);
        }

        private void DrawInspector(WorkspaceInventoryAsset asset)
        {
            inspector.Clear();
            inspector.Add(Text("ASSET INSPECTOR", "ua-rail-heading"));
            if (asset == null)
            {
                inspector.Add(Text("Select an asset to inspect its source metadata.", "ua-subtle"));
                return;
            }
            inspector.Add(Text(Path.GetFileName(asset.path), "ua-section-title"));
            inspector.Add(Text(asset.path, "ua-subtle"));
            inspector.Add(Row("Type", asset.type));
            inspector.Add(Row("GUID", asset.guid));
            inspector.Add(Row("Dependency hash", Short(asset.dependencyHash)));
            var index = TryDetails();
            var fact = index?.assets.FirstOrDefault(x => x.id == asset.guid &&
                x.dependencyHash == asset.dependencyHash);
            if (fact == null)
                inspector.Add(Text("Detailed structural record is not available in the " +
                    "bounded index. No functionality has been inferred.", "ua-subtle"));
            else
            {
                inspector.Add(Text("Component types", "ua-rail-heading"));
                inspector.Add(Text(string.Join(", ", fact.componentTypes ?? Array.Empty<string>()),
                    "ua-small"));
                inspector.Add(Text("Script dependencies", "ua-rail-heading"));
                inspector.Add(Text(string.Join(", ", fact.scriptPaths ?? Array.Empty<string>()),
                    "ua-small"));
                if (fact.truncated)
                    inspector.Add(Text("Some dependencies/components are truncated.", "ua-amber"));
            }
            var selectedAsset = asset;
            var analyzeButton = WorkspaceTaskDashboard.ActionButton(
                "Analyze with AI", () => AnalyzeSelectedAsset(selectedAsset));
            analyzeButton.tooltip = "One explicit, quota-consuming Codex analysis " +
                "with bounded read-only source. Results are unverified hypotheses.";
            analyzeButton.SetEnabled(!analyzing &&
                !WorkspaceKnowledgeAnalysisService.Busy &&
                !EditorApplication.isPlayingOrWillChangePlaymode &&
                WorkspaceAgentProviderHost.Active.CanStartTurn);
            inspector.Add(analyzeButton);
            var record = WorkspaceKnowledgeAnalysisService.Read()
                .FirstOrDefault(x => x.subjectGuid == asset.guid);
            if (record != null)
            {
                inspector.Add(Text(WorkspaceKnowledgeAnalysisService.IsCurrent(record)
                    ? "Saved AI interpretation · unverified"
                    : "Saved AI interpretation · source changed, needs reanalysis",
                    "ua-rail-heading"));
                inspector.Add(Text(record.interpretation, "ua-small"));
            }
            var captured = asset.path;
            var ping = WorkspaceTaskDashboard.ActionButton("Ping in Unity", () =>
            {
                var obj = AssetDatabase.LoadMainAssetAtPath(captured);
                if (obj != null) EditorGUIUtility.PingObject(obj);
            });
            ping.SetEnabled(AssetDatabase.LoadMainAssetAtPath(captured) != null);
            inspector.Add(ping);
        }

        private async void AnalyzeSelectedAsset(WorkspaceInventoryAsset asset)
        {
            if (asset == null || analyzing || WorkspaceKnowledgeAnalysisService.Busy) return;
            if (!EditorUtility.DisplayDialog("Analyze source with Codex",
                "Send bounded source and structural metadata for this asset to Codex? " +
                "This can use account quota. The result is saved only as an " +
                "UNVERIFIED interpretation, never a confirmed gameplay fact.",
                "Analyze once", "Cancel")) return;
            analyzing = true;
            analysisNotice = "Analyzing selected asset with Codex…";
            RenderContent();
            try
            {
                analysisNotice = await WorkspaceKnowledgeAnalysisService.AnalyzeAssetAsync(
                    asset, System.Threading.CancellationToken.None);
            }
            catch (Exception ex)
            {
                analysisNotice = "AI asset analysis failed: " + ex.Message;
            }
            finally
            {
                analyzing = false;
                RenderContent();
            }
        }

        private void DrawUnderstanding(VisualElement parent, WorkspaceInventorySnapshot snapshot)
        {
            parent.Add(Text("Saved structural facts can support hypotheses, " +
                "but no gameplay semantics are confirmed without source-specific " +
                "analysis and runtime evidence.", "ua-knowledge-info"));
            var detail = TryDetails();
            if (detail != null && !WorkspaceKnowledgeReadinessService.StructuralCurrent)
                parent.Add(Text("Structural detail revision has not been reconciled " +
                    "with the newest inventory. Related facts require refresh.", "ua-amber"));
            if (detail == null)
            {
                Section(parent, "STRUCTURAL UNDERSTANDING")
                    .Add(Text("Not analyzed yet. Sync inventory and launch a supported Task.",
                        "ua-subtle"));
                return;
            }
            var groups = detail.assets.GroupBy(x => x.assetType)
                .OrderBy(x => x.Key, StringComparer.Ordinal);
            foreach (var group in groups)
            {
                var card = Section(parent, group.Key.ToUpperInvariant() +
                    " · " + group.Count() + " records");
                foreach (var item in group.Take(4))
                    card.Add(Example(item));
                if (group.Count() > 4)
                    card.Add(Text("Showing 4 of " + group.Count() +
                        " records. Use Explorer to inspect more.", "ua-knowledge-note"));
            }
            var analyses = Section(parent, "SAVED AI INTERPRETATIONS");
            try
            {
                var entries = WorkspaceKnowledgeAnalysisService.Read();
                if (entries.Count == 0)
                    analyses.Add(Text("No AI interpretations saved. Select an asset " +
                        "in Explorer and choose Analyze with AI.", "ua-subtle"));
                foreach (var record in entries.Take(8))
                {
                    var fresh = WorkspaceKnowledgeAnalysisService.IsCurrent(record);
                    var entry = new VisualElement();
                    entry.AddToClassList("ua-knowledge-example");
                    entry.Add(Text(Path.GetFileName(record.path),
                        "ua-knowledge-example-title"));
                    entry.Add(Text(fresh ? "Unverified AI hypothesis" :
                        "Stale · source changed", "ua-knowledge-note"));
                    entry.Add(Text(record.interpretation, "ua-knowledge-example-detail"));
                    analyses.Add(entry);
                }
            }
            catch (Exception ex)
            {
                analyses.Add(Text("AI analysis cache unavailable: " + ex.Message, "ua-amber"));
            }
            var behavior = Section(parent, "GAMEPLAY & RUNTIME KNOWLEDGE");
            behavior.Add(Row("Gameplay rules", "Not yet established"));
            behavior.Add(Row("Runtime verification", "Tester required"));
            behavior.Add(Text("Source facts, saved hypotheses and runtime observations remain distinct. " +
                "Shared knowledge and conditional strategies are available in Knowledge & Experience.",
                "ua-subtle"));
        }

        private void DrawChanges(VisualElement parent, WorkspaceInventorySnapshot snapshot)
        {
            parent.Add(Text("Compares stable asset GUID, path and dependency hash " +
                "against the prior saved inventory. Startup sync detects offline edits.",
                "ua-knowledge-info"));
            if (snapshot == null)
            {
                Section(parent, "CHANGE HISTORY").Add(Text(
                    "No saved inventory; the first sync creates a baseline.", "ua-subtle"));
                return;
            }
            var recent = snapshot.changes ?? new List<WorkspaceInventoryChange>();
            var counts = new VisualElement();
            counts.AddToClassList("ua-knowledge-cards");
            counts.Add(Card("RECORDED CHANGES", recent.Count.ToString(),
                "Latest synchronization records"));
            counts.Add(Card("LAST CHECKED", "Saved",
                snapshot.checkedUtc));
            parent.Add(counts);
            var list = Section(parent, "CHANGES");
            if (recent.Count == 0)
                list.Add(Text("No recorded changes against the prior baseline.", "ua-subtle"));
            foreach (var item in recent.AsEnumerable().Reverse().Take(80))
            {
                var card = new VisualElement();
                card.AddToClassList("ua-knowledge-change");
                card.Add(Row(Path.GetFileName(item.path), item.kind));
                card.Add(Text(item.path, "ua-subtle"));
                if (!string.IsNullOrWhiteSpace(item.previousPath))
                    card.Add(Text("Previously: " + item.previousPath, "ua-subtle"));
                card.Add(Text(item.utc, "ua-subtle"));
                list.Add(card);
            }
            parent.Add(Text("Change tracking invalidates source assumptions; " +
                "it does not automatically verify new gameplay behavior.", "ua-subtle"));
        }

        private static WorkspaceKnowledgeIndex TryDetails()
        {
            try
            {
                return WorkspaceTaskContextService.HasIndex ?
                    WorkspaceProjectIntelligence.Load() : null;
            }
            catch (Exception) { return null; }
        }

        private static VisualElement Section(VisualElement parent, string heading)
        {
            var card = new VisualElement();
            card.AddToClassList("ua-knowledge-section");
            card.Add(Text(heading, "ua-rail-heading"));
            parent.Add(card);
            return card;
        }

        private static VisualElement Card(string name, string value, string detail)
        {
            var card = new VisualElement();
            card.AddToClassList("ua-knowledge-card");
            card.Add(Text(name, "ua-rail-heading"));
            card.Add(Text(value, "ua-knowledge-card-value"));
            card.Add(Text(detail, "ua-subtle"));
            return card;
        }

        private static VisualElement Example(WorkspaceAssetFact fact)
        {
            var row = new VisualElement();
            row.AddToClassList("ua-knowledge-example");
            var name = Path.GetFileName(fact.path);
            row.Add(Text(name, "ua-knowledge-example-title"));
            row.Add(Text(fact.path, "ua-knowledge-example-path"));
            var typeNames = fact.componentTypes ?? Array.Empty<string>();
            if (typeNames.Length > 0)
                row.Add(Text("Components: " + string.Join(", ",
                    typeNames.Take(3)), "ua-knowledge-example-detail"));
            else
                row.Add(Text("Structural metadata only · not verified gameplay",
                    "ua-knowledge-note"));
            if (fact.truncated)
                row.Add(Text("Partial dependency data", "ua-knowledge-note"));
            return row;
        }

        private static VisualElement Row(string label, string value)
        {
            var line = new VisualElement();
            line.AddToClassList("ua-knowledge-row");
            line.Add(Text(label, "ua-knowledge-row-name"));
            line.Add(Text(value, "ua-knowledge-row-value"));
            return line;
        }

        private static Label Text(string value, string css) =>
            WorkspaceTaskDashboard.StyledLabel(value ?? "", css);

        private static string Short(string source) =>
            string.IsNullOrEmpty(source) ? "—" :
            source.Substring(0, Math.Min(source.Length, 14));
    }
}
