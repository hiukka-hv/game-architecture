using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityAIWorkspace.Core.Modules;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // One reusable editor for any declarative Module template, no vendor/Module IDs.
    internal sealed class WorkspaceModulesPage
    {
        private VisualElement root, listPane, detailsPane, moduleSidebar;
        private TextField moduleSearch;
        private WorkspaceModuleTemplate draft;
        private string tab = "basic";
        private string notice = "";
        private string filter = "";
        private string savedDraftSnapshot = "";
        private VisualElement moduleBody;
        private ScrollView moduleListScroll, moduleDetailsScroll;
        private int redrawRevision;

        internal bool ConfirmLeave() => ConfirmDiscardDraft();

        private bool ConfirmDiscardDraft()
        {
            if (draft == null || string.Equals(savedDraftSnapshot,
                UnityEngine.JsonUtility.ToJson(draft), StringComparison.Ordinal))
                return true;
            return EditorUtility.DisplayDialog("Unsaved Module changes",
                "Discard unsaved changes to " + draft.name + "?\n" +
                "Keep editing to save the current Module first.",
                "Discard changes", "Keep editing");
        }

        private void UpdateResponsiveLayout()
        {
            if (root == null || moduleBody == null || moduleListScroll == null ||
                moduleDetailsScroll == null) return;
            var available = root.resolvedStyle.width;
            if (float.IsNaN(available) || available <= 0) return;
            var narrow = available < 710f;
            moduleBody.style.flexWrap = Wrap.NoWrap;
            moduleBody.style.flexDirection = narrow ? FlexDirection.Column : FlexDirection.Row;
            moduleSidebar.style.width = narrow ? Length.Percent(100) : new Length(230);
            moduleSidebar.style.height = narrow ? new Length(195) : StyleKeyword.Auto;
            moduleSidebar.style.minHeight = narrow ? 150 : 0;
            moduleSidebar.style.marginRight = narrow ? 0 : 14;
            moduleSidebar.style.marginBottom = narrow ? 10 : 0;
            moduleListScroll.style.minHeight = 0;
            moduleListScroll.style.flexGrow = 1;
            moduleDetailsScroll.style.minWidth = 0;
            moduleDetailsScroll.style.minHeight = 0;
            moduleDetailsScroll.style.flexGrow = 1;
        }

        internal VisualElement Build()
        {
            root = new VisualElement();
            root.AddToClassList("ua-page");
            root.AddToClassList("ua-modules-page");
            root.style.flexGrow = 1;
            root.style.minHeight = 0;
            var heading = new VisualElement();
            heading.AddToClassList("ua-modules-header");
            heading.style.flexDirection = FlexDirection.Row;
            heading.style.flexWrap = Wrap.Wrap;
            heading.style.alignItems = Align.Center;
            heading.Add(L("Modules", "ua-section-title"));
            heading.Add(B("+ New Module", () =>
            {
                if (!ConfirmDiscardDraft()) return;
                draft = WorkspaceModuleTemplateStore.New();
                savedDraftSnapshot = UnityEngine.JsonUtility.ToJson(draft);
                tab = "basic";
                notice = "New Module draft. Save it to make this method available to future Tasks.";
                Redraw(true);
            }, true));
            root.Add(heading);
            root.Add(L("Create reusable adaptive methods. Modules do not grant tools, " +
                "start an Agent or require a custom C# executor.", "ua-subtle"));

            var body = new VisualElement();
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexWrap = Wrap.NoWrap;
            moduleBody = body;

            // The search stays visible while the long template list scrolls,
            // matching the Task history sidebar.
            moduleSidebar = new VisualElement();
            moduleSidebar.AddToClassList("ua-modules-sidebar");
            moduleSidebar.style.flexDirection = FlexDirection.Column;
            moduleSidebar.style.flexShrink = 0;
            moduleSidebar.style.width = 230;
            moduleSidebar.style.marginRight = 14;
            moduleSearch = new TextField { value = filter };
            moduleSearch.AddToClassList("ua-workspace-input");
            moduleSearch.AddToClassList("ua-modules-search");
            moduleSearch.textEdition.placeholder = "Search Modules...";
            moduleSearch.tooltip = "Filter Module names";
            moduleSearch.RegisterValueChangedCallback(e =>
            {
                filter = e.newValue ?? "";
                if (moduleListScroll != null)
                    moduleListScroll.scrollOffset = UnityEngine.Vector2.zero;
                DrawList();
            });
            moduleSidebar.Add(moduleSearch);
            var sidebar = new ScrollView(ScrollViewMode.Vertical);
            moduleListScroll = sidebar;
            sidebar.AddToClassList("ua-modules-list-scroll");
            sidebar.style.flexGrow = 1;
            sidebar.style.minHeight = 0;
            listPane = new VisualElement();
            sidebar.Add(listPane);
            moduleSidebar.Add(sidebar);
            body.Add(moduleSidebar);

            var main = new ScrollView(ScrollViewMode.Vertical);
            moduleDetailsScroll = main;
            main.style.flexGrow = 1;
            main.style.minWidth = 280;
            main.style.minHeight = 200;
            detailsPane = new VisualElement();
            detailsPane.style.paddingRight = 12;
            detailsPane.style.paddingBottom = 24;
            main.Add(detailsPane);
            body.Add(main);
            root.Add(body);
            root.RegisterCallback<GeometryChangedEvent>(_ => UpdateResponsiveLayout());
            Redraw();
            UpdateResponsiveLayout();
            return root;
        }

        private void Redraw(bool resetDetailsScroll = false)
        {
            if (root == null) return;
            var listOffset = moduleListScroll != null ? moduleListScroll.scrollOffset.y : 0f;
            var detailOffset = !resetDetailsScroll && moduleDetailsScroll != null ?
                moduleDetailsScroll.scrollOffset.y : 0f;
            listPane.Clear();
            detailsPane.Clear();

            DrawList();

            if (!string.IsNullOrWhiteSpace(notice))
                detailsPane.Add(L(notice, "ua-agent-notice"));
            if (draft == null)
            {
                detailsPane.Add(L("Select or create a Module", "ua-section-title"));
                detailsPane.Add(L("Templates define AI instructions, workflow, selection " +
                    "preferences, required capabilities and success criteria. " +
                    "Tasks may also run without a Module.", "ua-small"));
                WorkspaceTypography.ApplyTree(root);
                RestoreScroll(listOffset, detailOffset);
                return;
            }

            var head = new VisualElement();
            head.AddToClassList("ua-modules-actions");
            head.style.flexDirection = FlexDirection.Row;
            head.style.flexWrap = Wrap.Wrap;
            head.Add(L(draft.name + " · revision " + draft.revision, "ua-section-title"));
            head.Add(B("Save Module", Save, true));
            head.Add(B("Duplicate", () =>
            {
                if (!ConfirmDiscardDraft()) return;
                try
                {
                    if (draft.revision > 0)
                        draft = WorkspaceModuleTemplateStore.Duplicate(draft.id);
                    else
                    {
                        draft.id = WorkspaceModuleTemplateStore.New().id;
                        draft.name += " Copy";
                    }
                    savedDraftSnapshot = UnityEngine.JsonUtility.ToJson(draft);
                    notice = "Review this duplicate, then Save.";
                    Redraw();
                }
                catch (Exception ex) { ShowError(ex); }
            }));
            if (draft.revision > 0 && !draft.archived)
                head.Add(B("Archive", () =>
                {
                    if (!ConfirmDiscardDraft()) return;
                    if (!EditorUtility.DisplayDialog("Archive Module",
                        "Archive this Module template? Existing Task history is preserved.",
                        "Archive", "Cancel")) return;
                    try
                    {
                        WorkspaceModuleTemplateStore.SetArchived(
                            draft.id, draft.revision, true);
                        draft = null;
                        savedDraftSnapshot = "";
                        notice = "Module archived. Existing Task journals are unchanged.";
                        Redraw();
                    }
                    catch (Exception ex) { ShowError(ex); }
                }));
            detailsPane.Add(head);

            var nav = new VisualElement();
            nav.AddToClassList("ua-modules-tabs");
            nav.style.flexDirection = FlexDirection.Row;
            nav.style.flexWrap = Wrap.Wrap;
            nav.Add(Tab("Basic", "basic"));
            nav.Add(Tab("Advanced", "advanced"));
            nav.Add(B("Preview method", PreviewMethod));
            detailsPane.Add(nav);

            if (tab == "basic") DrawBasic();
            if (tab == "advanced") DrawAdvanced();
            WorkspaceTypography.ApplyTree(root);
            RestoreScroll(listOffset, detailOffset);
        }

        private void RestoreScroll(float listOffset, float detailOffset)
        {
            var version = ++redrawRevision;
            var list = moduleListScroll;
            var details = moduleDetailsScroll;
            if (list != null)
                list.schedule.Execute(() =>
                {
                    if (version == redrawRevision && list == moduleListScroll &&
                        list.panel != null)
                        list.scrollOffset = new UnityEngine.Vector2(0f,
                            UnityEngine.Mathf.Min(listOffset, list.verticalScroller.highValue));
                }).ExecuteLater(35);
            if (details != null)
                details.schedule.Execute(() =>
                {
                    if (version == redrawRevision && details == moduleDetailsScroll &&
                        details.panel != null)
                        details.scrollOffset = new UnityEngine.Vector2(0f,
                            UnityEngine.Mathf.Min(detailOffset, details.verticalScroller.highValue));
                }).ExecuteLater(35);
        }

        private void DrawList()
        {
            // Rebuilding this pane never touches the draft or any persisted data.
            listPane.Clear();
            try
            {
                var items = WorkspaceModuleTemplateStore.All();
                listPane.Add(L(items.Count + " Module template(s)", "ua-subtle"));
                foreach (var entry in items)
                {
                    if (!string.IsNullOrWhiteSpace(filter) &&
                        entry.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    var selected = entry;
                    var button = B(entry.name + (entry.enabled ? "" : " (disabled)"), () =>
                    {
                        if (draft != null && draft.id == selected.id) return;
                        if (!ConfirmDiscardDraft()) return;
                        draft = WorkspaceModuleTemplateStore.Clone(selected);
                        savedDraftSnapshot = UnityEngine.JsonUtility.ToJson(draft);
                        tab = "basic";
                        notice = "";
                        Redraw(true);
                    });
                    button.AddToClassList("ua-modules-list-item");
                    if (draft != null && draft.id == entry.id)
                        button.AddToClassList("ua-modules-list-item-active");
                    button.style.whiteSpace = WhiteSpace.Normal;
                    button.style.marginBottom = 5;
                    listPane.Add(button);
                }
                if (items.Count == 0)
                    listPane.Add(L("No custom templates. Create one to begin.", "ua-small"));
            }
            catch (Exception ex)
            {
                listPane.Add(L("Unable to read Modules: " + ex.Message, "ua-amber"));
            }
        }

        private void DrawBasic()
        {
            detailsPane.Add(T("Module name", draft.name, v => draft.name = v));
            detailsPane.Add(T("Purpose", draft.description,
                v => draft.description = v, true));
            detailsPane.Add(T("When should AI use this Module?", draft.whenToUse,
                v => draft.whenToUse = v, true));
            detailsPane.Add(T("Instructions", draft.instructions,
                v => draft.instructions = v, true));
            var toggle = new Toggle("Enabled") { value = draft.enabled };
            toggle.RegisterValueChangedCallback(e => draft.enabled = e.newValue);
            detailsPane.Add(toggle);
        }

        private void DrawAdvanced()
        {
            Group("Discovery & Adaptation", () =>
            {
                detailsPane.Add(T("What must be discovered?", draft.discovery,
                    v => draft.discovery = v, true));
                detailsPane.Add(T("How should the method adapt?", draft.adaptation,
                    v => draft.adaptation = v, true));
            });
            Group("Workflow", DrawWorkflow);
            Group("Skills & Capabilities", DrawSkills);
            Group("Learning & Memory", () =>
            {
                detailsPane.Add(T("What should be learned from outcomes?", draft.learning,
                    v => draft.learning = v, true));
                detailsPane.Add(T("Reuse, applicability and revalidation policy", draft.memory,
                    v => draft.memory = v, true));
            });
            Group("Verification & Restrictions", () =>
            {
                detailsPane.Add(T("Restrictions", draft.restrictions,
                    v => draft.restrictions = v, true));
                DrawVerification();
            });
            Group("Continuation & Recovery", () =>
                detailsPane.Add(T("Checkpoints, uncertainty and recovery", draft.recovery,
                    v => draft.recovery = v, true)));
        }

        private void Group(string title, Action draw)
        {
            var parent = detailsPane;
            var section = new Foldout { text = title, value = false };
            section.AddToClassList("ua-modules-foldout");
            parent.Add(section);
            detailsPane = section;
            try { draw(); }
            finally { detailsPane = parent; }
        }

        private void PreviewMethod()
        {
            try
            {
                var context = WorkspaceModuleContextComposer.Prepare(draft,
                    Array.Empty<string>(), Array.Empty<string>());
                Redraw();
                detailsPane.Add(L("Draft preview. Runtime capabilities have not been supplied; " +
                    "listed requirements remain unresolved. No Agent or Tool is called.", "ua-subtle"));
                var preview = new TextField
                {
                    multiline = true, isReadOnly = true, value = context.ToContextText()
                };
                preview.AddToClassList("ua-workspace-input");
                preview.AddToClassList("ua-workspace-input-multiline");
                preview.style.minHeight = 220;
                preview.style.whiteSpace = WhiteSpace.Normal;
                detailsPane.Add(preview);
                WorkspaceTypography.ApplyTree(root);
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void DrawWorkflow()
        {
            detailsPane.Add(L("Steps guide the Agent. They are not hardcoded commands. " +
                "Conditional and optional steps are resolved during Task planning.",
                "ua-small"));
            foreach (var step in draft.workflow.ToArray())
            {
                var box = WorkspaceTaskDashboard.Card(step.title);
                box.style.marginBottom = 10;
                box.Add(T("Step title", step.title, v => step.title = v));
                box.Add(T("Step instructions", step.instruction,
                    v => step.instruction = v, true));
                var kind = new PopupField<string>("Type",
                    new List<string> { "mandatory", "optional", "conditional" },
                    new List<string> { "mandatory", "optional", "conditional" }.IndexOf(step.kind));
                kind.RegisterValueChangedCallback(e => step.kind = e.newValue);
                box.Add(kind);
                box.Add(T("Condition (for conditional steps)",
                    step.condition, v => step.condition = v));
                var tools = new VisualElement();
                tools.style.flexDirection = FlexDirection.Row;
                tools.style.flexWrap = Wrap.Wrap;
                tools.Add(B("Up", () => MoveStep(step, -1)));
                tools.Add(B("Down", () => MoveStep(step, 1)));
                tools.Add(B("Remove", () =>
                {
                    draft.workflow.Remove(step);
                    Redraw();
                }));
                box.Add(tools);
                detailsPane.Add(box);
            }
            detailsPane.Add(B("+ Add step", () =>
            {
                draft.workflow.Add(new WorkspaceModuleStep
                {
                    id = Guid.NewGuid().ToString("N"),
                    title = "New step",
                    instruction = "Describe the intended outcome."
                });
                Redraw();
            }));
        }

        private void DrawSkills()
        {
            var policy = new PopupField<string>("Skill selection",
                new List<string> { "auto", "priority" },
                draft.skillPolicy == "priority" ? 1 : 0);
            policy.RegisterValueChangedCallback(e => draft.skillPolicy = e.newValue);
            detailsPane.Add(policy);
            detailsPane.Add(L("Auto: rank enabled, compatible installed Skills. " +
                "Priority: prefer selected Skills when they remain compatible. " +
                "Neither mode grants Tool access.", "ua-small"));
            try
            {
                var entries = WorkspaceSharedSkillCatalog.Load().Registered;
                detailsPane.Add(L("Preferred Skills (optional)", "ua-rail-heading"));
                foreach (var skill in entries)
                {
                    var id = skill.Id;
                    var toggle = new Toggle(skill.Name + " · " + id)
                    {
                        value = draft.preferredSkillIds.Contains(id)
                    };
                    toggle.SetEnabled(skill.Enabled);
                    toggle.RegisterValueChangedCallback(e =>
                    {
                        if (e.newValue && !draft.preferredSkillIds.Contains(id))
                            draft.preferredSkillIds.Add(id);
                        if (!e.newValue) draft.preferredSkillIds.Remove(id);
                    });
                    detailsPane.Add(toggle);
                }
                detailsPane.Add(B("Preview matching Skills", () =>
                {
                    try
                    {
                        var match = WorkspaceModuleSkillSelector.Select(
                            draft, draft.whenToUse + " " + draft.description,
                            Array.Empty<string>());
                        notice = "Skill candidates: " +
                            (match.Skills.Count == 0 ? "none" :
                                string.Join(", ", match.Skills.Select(x => x.Name))) +
                            (match.Warnings.Count > 0 ?
                                ". " + string.Join("; ", match.Warnings) : "");
                        Redraw();
                    }
                    catch (Exception ex) { ShowError(ex); }
                }));
            }
            catch (Exception ex)
            {
                detailsPane.Add(L("Skill library unavailable: " + ex.Message, "ua-amber"));
            }
            detailsPane.Add(T("Skill selection guidance", draft.skillGuidance,
                v => draft.skillGuidance = v, true));
            detailsPane.Add(T("Required capabilities (stable identifiers, one per line)",
                string.Join("\n", draft.requiredCapabilities),
                v => draft.requiredCapabilities = Lines(v), true));
            detailsPane.Add(L("Describe required abilities using the host capability catalog. " +
                "The execution host maps capabilities to actual Tools and checks permission.", "ua-subtle"));
            detailsPane.Add(T("Exact Tool requirements (optional, one ID per line)",
                string.Join("\n", draft.requiredToolIds),
                v => draft.requiredToolIds = Lines(v), true));
            detailsPane.Add(L("Required IDs are capability checks, not commands or permissions. " +
                "A Task must stop if a required Tool is not registered.", "ua-subtle"));
        }

        private void DrawVerification()
        {
            var labels = new List<string>
            {
                "Run directly (read-only)", "Review plan first", "Analysis (legacy review)"
            };
            var mode = new PopupField<string>("Execution policy", labels,
                draft.executionMode == WorkspaceModuleDefinition.DirectExecutionMode ? 0 :
                    draft.executionMode == "analysis" ? 2 : 1);
            mode.RegisterValueChangedCallback(e => draft.executionMode =
                e.newValue == labels[0] ? WorkspaceModuleDefinition.DirectExecutionMode :
                e.newValue == labels[2] ? "analysis" : "approval");
            detailsPane.Add(mode);
            detailsPane.Add(L("Run directly starts read-only work after Send. Review plan first waits for your " +
                "approval. Legacy analysis keeps its existing review behavior. " +
                "None of these policies grants project writes or gameplay actions.",
                "ua-subtle"));
            detailsPane.Add(T("Verification and success criteria", draft.verification,
                v => draft.verification = v, true));
            detailsPane.Add(T("Output format", draft.outputFormat,
                v => draft.outputFormat = v, true));
        }

        private void MoveStep(WorkspaceModuleStep step, int delta)
        {
            var index = draft.workflow.IndexOf(step);
            var next = index + delta;
            if (next < 0 || next >= draft.workflow.Count) return;
            draft.workflow.RemoveAt(index);
            draft.workflow.Insert(next, step);
            Redraw();
        }

        private void Save()
        {
            try
            {
                draft = WorkspaceModuleTemplateStore.Save(draft, draft.revision);
                savedDraftSnapshot = UnityEngine.JsonUtility.ToJson(draft);
                notice = "Saved template revision " + draft.revision +
                    ". This Module supplies Task guidance, not execution permissions.";
                Redraw();
            }
            catch (Exception ex) { ShowError(ex); }
        }

        private void ShowError(Exception ex)
        {
            notice = "Module: " + ex.Message;
            Redraw();
        }

        private Button Tab(string title, string id)
        {
            var b = B(title, () => { if (tab == id) return; tab = id; Redraw(true); });
            b.AddToClassList("ua-modules-tab");
            if (tab == id) b.AddToClassList("ua-task-filter-active");
            return b;
        }

        private static VisualElement T(string label, string value,
            Action<string> changed, bool multiline = false)
        {
            var box = new VisualElement();
            box.AddToClassList("ua-modules-field");
            box.style.marginBottom = 16;
            box.Add(L(label, "ua-small"));
            var input = new TextField { multiline = multiline, value = value ?? "" };
            input.AddToClassList("ua-workspace-input");
            input.style.minWidth = 0;
            input.style.flexShrink = 0;
            if (multiline)
            {
                input.AddToClassList("ua-workspace-input-multiline");
                input.style.minHeight = 100;
            }
            input.textEdition.placeholder = "Enter " + label + "...";
            input.RegisterValueChangedCallback(e => changed(e.newValue ?? ""));
            box.Add(input);
            return box;
        }

        private static List<string> Lines(string value) =>
            (value ?? "").Split(new[] { '\n', '\r' },
                StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Where(x => x.Length > 0)
                .Distinct(StringComparer.Ordinal).ToList();

        private static Label L(string t, string css) =>
            WorkspaceTaskDashboard.StyledLabel(t, css);

        private static Button B(string t, Action click, bool primary = false) =>
            WorkspaceTaskDashboard.ActionButton(t, click, primary);
    }
}
