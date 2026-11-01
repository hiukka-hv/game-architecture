using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Skill library only. Module templates choose enabled Skills automatically.
    internal sealed class WorkspaceSkillsPage
    {
        private VisualElement root, content;
        private ScrollView pageScroll, installedResultsScroll;
        private int scrollRevision, resultsRevision;
        private float installedResultsOffset;
        private string tab = "installed";
        private string search = "", status = "", urlDraft;
        private bool refreshing;
        private const string UrlHint = "HTTPS Git repository containing skills/<name>/SKILL.md";

        internal VisualElement Build()
        {
            root = new VisualElement();
            root.AddToClassList("ua-page");
            root.AddToClassList("ua-skills-page");
            root.style.flexGrow = 1;
            root.style.minHeight = 0;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            pageScroll = scroll;
            scroll.AddToClassList("ua-scroll");
            scroll.style.flexGrow = 1;
            content = new VisualElement();
            content.style.paddingTop = 14;
            content.style.paddingRight = 18;
            content.style.paddingBottom = 16;
            content.style.paddingLeft = 18;
            scroll.Add(content);
            root.Add(scroll);
            Render();
            return root;
        }

        private void Render(bool resetScroll = false)
        {
            if (content == null) return;
            var scroll = pageScroll;
            var offset = !resetScroll && scroll != null ? scroll.scrollOffset.y : 0f;
            if (installedResultsScroll != null && installedResultsScroll.panel != null)
                installedResultsOffset = installedResultsScroll.scrollOffset.y;
            installedResultsScroll = null;
            content.Clear();
            content.Add(Label("Skills", "ua-section-title"));
            var introduction = Label("Project Skill library. Task planning selects enabled, compatible Skills " +
                "automatically from the selected Module template.", "ua-small");
            introduction.AddToClassList("ua-skills-intro");
            content.Add(introduction);

            var nav = new VisualElement();
            nav.AddToClassList("ua-skills-tabs");
            nav.style.flexDirection = FlexDirection.Row;
            nav.style.flexWrap = Wrap.Wrap;
            nav.style.marginTop = 12;
            nav.style.marginBottom = 12;
            nav.Add(TabButton("Installed", "installed"));
            nav.Add(TabButton("Install", "install"));
            content.Add(nav);
            if (!string.IsNullOrEmpty(status))
            {
                var notice = Label(status, "ua-agent-notice");
                notice.style.whiteSpace = WhiteSpace.Normal;
                content.Add(notice);
            }
            try
            {
                if (tab == "installed") RenderInstalled();
                else RenderInstall();
            }
            catch (Exception ex)
            {
                content.Add(Label("Skills: " + ex.Message, "ua-agent-notice"));
            }
            WorkspaceTypography.ApplyTree(content);
            var revision = ++scrollRevision;
            if (scroll != null)
                scroll.schedule.Execute(() =>
                {
                    if (scroll == pageScroll && revision == scrollRevision &&
                        scroll.panel != null)
                        scroll.scrollOffset = new Vector2(0f,
                            Mathf.Min(offset, scroll.verticalScroller.highValue));
                }).ExecuteLater(35);
        }

        private Button TabButton(string title, string id)
        {
            var button = Action(title, () =>
            {
                if (tab == id) return;
                tab = id;
                status = "";
                Render(true);
            });
            button.AddToClassList("ua-skills-tab");
            if (tab == id) button.AddToClassList("ua-knowledge-tab-active");
            button.style.marginRight = 10;
            button.style.marginBottom = 6;
            return button;
        }

        private void RenderInstalled()
        {
            var head = new VisualElement();
            head.AddToClassList("ua-headerline");
            head.AddToClassList("ua-skills-heading");
            head.Add(Label("Installed Skills", "ua-section-title"));
            head.Add(Action("Install more", () => { tab = "install"; Render(true); }, true));
            content.Add(head);

            var entries = WorkspaceSharedSkillCatalog.Load().Registered;
            content.Add(Label(entries.Count + " Skills available in this project. " +
                "Bundled Skills are read-only; imported Skills can be enabled or removed.",
                "ua-small"));
            var searchBox = new TextField("Search") { value = search };
            searchBox.AddToClassList("ua-workspace-input");
            searchBox.textEdition.placeholder = "Search installed Skills...";
            searchBox.style.marginTop = 10;
            searchBox.style.marginBottom = 8;
            content.Add(searchBox);

            var resultsHost = new VisualElement();
            resultsHost.AddToClassList("ua-skills-results-host");
            content.Add(resultsHost);
            var results = new VisualElement();
            void UpdateResults()
            {
                results.Clear();
                resultsHost.Clear();
            var filtered = entries.Where(x => string.IsNullOrWhiteSpace(search) ||
                (x.Name ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.Description ?? "").IndexOf(search,
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                (x.Id ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToArray();
            if (filtered.Length > 6)
            {
                var listScroll = new ScrollView(ScrollViewMode.Vertical);
                listScroll.AddToClassList("ua-skills-results-scroll");
                listScroll.style.height = Mathf.Max(260f,
                    Mathf.Min(490f, root.resolvedStyle.height > 0f ?
                        root.resolvedStyle.height - 295f : 440f));
                listScroll.Add(results);
                resultsHost.Add(listScroll);
                installedResultsScroll = listScroll;
                var saved = installedResultsOffset;
                var revision = ++resultsRevision;
                listScroll.schedule.Execute(() =>
                {
                    if (revision == resultsRevision &&
                        listScroll == installedResultsScroll &&
                        listScroll.panel != null)
                        listScroll.scrollOffset = new Vector2(0f,
                            Mathf.Min(saved, listScroll.verticalScroller.highValue));
                }).ExecuteLater(40);
            }
            else
            {
                installedResultsScroll = null;
                installedResultsOffset = 0f;
                resultsHost.Add(results);
            }
            if (filtered.Length == 0)
                results.Add(Label(entries.Count == 0 ?
                    "No installed Skills. Open Install to add SKILL.md or a repository." :
                    "No matching Skills.", "ua-small"));
            foreach (var skill in filtered)
            {
                var entry = Card();
                entry.AddToClassList("ua-skill-entry");
                var line = Row();
                line.AddToClassList("ua-skill-entry-heading");
                var nameBlock = new VisualElement();
                nameBlock.AddToClassList("ua-skill-entry-info");
                nameBlock.style.flexGrow = 1;
                nameBlock.style.minWidth = 150;
                nameBlock.Add(Label(skill.Name, "ua-task-title"));
                nameBlock.Add(Label(skill.Id.StartsWith("bundled:",
                    StringComparison.Ordinal) ? "Bundled · Read-only" :
                    "Installed · " + (skill.Enabled ? "Enabled" : "Disabled"), "ua-subtle"));
                line.Add(nameBlock);

                var installed = skill.Id.StartsWith("installed:",
                    StringComparison.Ordinal) ?
                    WorkspaceInstalledSkills.Installed.FirstOrDefault(x =>
                        "installed:" + x.id == skill.Id) : null;
                if (installed != null)
                {
                    var legacySkill = installed;
                    var enabled = new Toggle("Enabled") { value = installed.enabled };
                    enabled.RegisterValueChangedCallback(e => Try(() =>
                    {
                        legacySkill.enabled = e.newValue;
                        WorkspaceInstalledSkills.Save();
                    }, "Skill state saved. Existing running Tasks are unchanged."));
                    line.Add(enabled);
                }
                entry.Add(line);
                if (!string.IsNullOrWhiteSpace(skill.Description))
                    entry.Add(Label(skill.Description, "ua-small"));
                entry.Add(Label("Version: " + skill.Version + " · ID: " + skill.Id,
                    "ua-subtle"));
                var actions = Row();
                actions.AddToClassList("ua-skill-entry-actions");
                actions.style.marginTop = 9;
                actions.Add(Action("Open SKILL.md", () => Try(() =>
                    EditorUtility.OpenWithDefaultApp(
                        WorkspaceSharedSkillCatalog.SkillFile(skill)), "Opened Skill source.")));
                if (installed != null)
                {
                    var value = installed;
                    actions.Add(Action("Update source", () => Try(() =>
                        WorkspaceInstalledSkills.Install(value.source, true, value.version, value.enabled),
                        "Updated Skill from its original source.")));
                    actions.Add(Action("Uninstall", () =>
                    {
                        if (!EditorUtility.DisplayDialog("Uninstall Skill",
                            "Archive " + value.name + " from this project? " +
                            "Existing Task history is not changed; Modules that refer " +
                            "to it will need a new selection.", "Uninstall", "Cancel")) return;
                        Try(() => WorkspaceInstalledSkills.Uninstall(value),
                            "Skill archived; Module configurations were preserved.");
                    }));
                }
                entry.Add(actions);
                results.Add(entry);
            }

            }
            searchBox.RegisterValueChangedCallback(e =>
            {
                search = e.newValue ?? "";
                installedResultsOffset = 0f;
                UpdateResults();
            });
            UpdateResults();
        }

        private void RenderInstall()
        {
            content.Add(Label("Install from local file", "ua-section-title"));
            content.Add(Label("Import SKILL.md directly or choose a folder with " +
                "SKILL.md and companion assets. Imported Skills remain project-scoped.",
                "ua-small"));
            var local = Row();
            local.style.marginTop = 8;
            local.style.marginBottom = 14;
            local.Add(Action("Choose SKILL.md", () =>
            {
                var file = EditorUtility.OpenFilePanel("Import SKILL.md",
                    "", "md");
                if (string.IsNullOrWhiteSpace(file)) return;
                Try(() => WorkspaceInstalledSkills.Install(file), "SKILL.md installed.");
            }, true));
            local.Add(Action("Choose folder", () =>
            {
                var path = EditorUtility.OpenFolderPanel(
                    "Import Skill folder", "", "");
                if (string.IsNullOrWhiteSpace(path)) return;
                Try(() => WorkspaceInstalledSkills.Install(path), "Skill folder installed.");
            }));
            content.Add(local);

            var section = Card();
            section.Add(Label("Git repository source", "ua-section-title"));
            section.Add(Label("Default: official Unity agent plugin. " +
                "You can replace this URL with another trusted HTTPS repository.",
                "ua-small"));
            if (urlDraft == null) urlDraft = UnitySkillSource.RepositoryUrl;
            var urlField = new TextField("Repository URL") { value = urlDraft };
            urlField.AddToClassList("ua-workspace-input");
            urlField.textEdition.placeholder = "https://github.com/organization/repository";
            urlField.RegisterValueChangedCallback(e => urlDraft = e.newValue);
            urlField.tooltip = UrlHint;
            urlField.style.marginTop = 8;
            section.Add(urlField);
            var buttons = Row();
            buttons.style.marginTop = 8;
            buttons.Add(Action("Save URL", () => Try(() =>
            {
                UnitySkillSource.SetRepositoryUrl(urlDraft);
                urlDraft = UnitySkillSource.RepositoryUrl;
            }, "Repository URL saved for this project. Refresh to discover Skills.")));
            buttons.Add(Action("Reset to Unity", () =>
            {
                if (UnitySkillSource.RepositoryUrl != UnitySkillSource.DefaultUrl &&
                    !EditorUtility.DisplayDialog("Restore Unity Skill source",
                        "Reset the source URL to Unity-Technologies/unity-agent-plugin? " +
                        "Installed Skills and previously downloaded source caches " +
                        "will be kept.", "Reset", "Cancel")) return;
                Try(() =>
                {
                    UnitySkillSource.ResetToUnity();
                    urlDraft = UnitySkillSource.RepositoryUrl;
                }, "Official Unity repository restored. Refresh to discover Skills.");
            }));
            section.Add(buttons);
            section.Add(Label("Default: " + UnitySkillSource.DefaultUrl, "ua-subtle"));
            content.Add(section);

            var listing = Card();
            var line = Row();
            line.AddToClassList("ua-skills-heading");
            line.Add(Label("Repository catalog", "ua-section-title"));
            line.Add(Action(refreshing || UnitySkillSource.Busy ?
                "Refreshing..." : "Refresh catalog", RefreshCatalog, true));
            content.Add(listing);
            listing.Add(line);
            listing.Add(Label(UnitySkillSource.Busy ?
                "Git is downloading. The refresh may take some time." :
                UnitySkillSource.Folders.Count == 0 ?
                    "No cached catalog for the selected URL. Refresh to load Skills." :
                    UnitySkillSource.Folders.Count + " available Skills · revision " +
                    (UnitySkillSource.Revision ?? "unknown").Substring(0,
                        Math.Min(10, (UnitySkillSource.Revision ?? "unknown").Length)),
                "ua-small"));
            foreach (var folder in UnitySkillSource.Folders)
            {
                var skillFolder = folder;
                var row = Card();
                row.Add(Label(Path.GetFileName(skillFolder), "ua-task-title"));
                var installed = WorkspaceSharedSkillCatalog.Load().Registered
                    .Any(x => x.Name == Path.GetFileName(skillFolder));
                row.Add(Label(installed ? "Name already in library" :
                    "Available to install", "ua-subtle"));
                row.Add(Action(installed ? "Install / Update" : "Install", () =>
                    Try(() =>
                    {
                        WorkspaceInstalledSkills.Install(skillFolder, true,
                            UnitySkillSource.Revision ?? "repository", false);
                    }, "Skill installed from repository (disabled until enabled).")));
                listing.Add(row);
            }
            listing.Add(Label("Source content is untrusted reference material. " +
                "Installing a Skill does not grant execution permissions.", "ua-subtle"));
        }

        private async void RefreshCatalog()
        {
            if (refreshing || UnitySkillSource.Busy) return;
            refreshing = true;
            status = "Checking repository...";
            Render();
            try
            {
                await UnitySkillSource.Refresh();
                status = "Catalog loaded. Choose Skills to install.";
            }
            catch (Exception ex) { status = "Catalog refresh failed: " + ex.Message; }
            finally { refreshing = false; Render(); }
        }

        private void Try(Action operation, string success)
        {
            try { operation(); status = success; }
            catch (Exception ex) { status = ex.Message; }
            Render();
        }

        private static VisualElement Card()
        {
            var card = new VisualElement();
            card.AddToClassList("ua-card");
            card.style.paddingTop = 12;
            card.style.paddingBottom = 12;
            card.style.paddingLeft = 12;
            card.style.paddingRight = 12;
            card.style.marginBottom = 10;
            return card;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            return row;
        }

        private static Label Label(string text, string css) =>
            WorkspaceTaskDashboard.StyledLabel(text, css);
        private static Button Action(string name, Action onClick, bool primary = false)
        {
            var button = WorkspaceTaskDashboard.ActionButton(name, onClick, primary);
            button.style.marginRight = 8;
            button.style.marginBottom = 6;
            return button;
        }
    }
}
