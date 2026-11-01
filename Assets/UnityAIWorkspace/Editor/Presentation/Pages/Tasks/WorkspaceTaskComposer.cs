using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Entry point and presentation only. Creating a session grants no execution rights.
    internal static class WorkspaceTaskComposer
    {
        internal static VisualElement Build(string initialGoal, Action<string> onGoalChanged,
            Action onStart, Action onCancel, bool canStart, string warning)
        {
            var root = new VisualElement();
            root.AddToClassList("ua-task-workbench-composer");
            root.Add(WorkspaceTaskDashboard.StyledLabel("New Task", "ua-section-title"));
            root.Add(WorkspaceTaskDashboard.StyledLabel(
                "Describe a goal. Start a General Task or choose an optional guiding Module.",
                "ua-subtle"));

            var input = new TextField { multiline = true, isDelayed = false,
                isReadOnly = false };
            input.AddToClassList("ua-task-goal");
            input.AddToClassList("ua-workspace-input-multiline");
            input.textEdition.placeholder = "Describe the goal for this Task...";
            input.value = initialGoal ?? "";
            input.tooltip = "Describe the initial goal; more requests can be added in the same session.";
            var edit = input.Q<VisualElement>(className: TextField.inputUssClassName);
            if (edit != null) { edit.style.minWidth = 0; WorkspaceTypography.ApplyTo(edit); }
            root.Add(input);

            var status = WorkspaceTaskDashboard.StyledLabel("", "ua-task-workbench-note");
            var tools = new VisualElement();
            tools.AddToClassList("ua-task-workbench-controls");
            Button modules = null;
            Button models = null;
            Button start = null;

            void RefreshSelection()
            {
                var moduleId = WorkspaceTaskDraftSettings.PreferredModuleId;
                var module = string.IsNullOrEmpty(moduleId) ? null :
                    WorkspaceModuleTemplateStore.Find(moduleId);
                modules.text = string.IsNullOrEmpty(moduleId) ? "General Task ▾" :
                    (module?.name ?? "Unavailable Module") + " ▾";
                var model = WorkspaceTaskDraftSettings.EffectiveModel;
                models.text = (string.IsNullOrWhiteSpace(model) ? "Agent model" : model) +
                    " · " + (string.IsNullOrWhiteSpace(WorkspaceTaskDraftSettings.EffectiveEffort)
                        ? "Default" : WorkspaceTaskDraftSettings.EffectiveEffort) + " ▾";
                var validModule = string.IsNullOrEmpty(moduleId) ||
                    (module != null && module.enabled && !module.archived);
                status.text = !validModule ? "Selected Module is unavailable." :
                    module == null ? "General Task · Agent chooses the working method." :
                        "Guided by " + module.name + " · A definition snapshot is saved with the Task.";
                var length = (input.value ?? "").Trim().Length;
                if (start != null)
                    start.SetEnabled(canStart && length > 0 && length <= 16000 && validModule);
            }

            modules = WorkspaceTaskDashboard.ActionButton("General Task ▾", () =>
            {
                var menu = new List<WorkspaceMenuItem> {
                    WorkspaceMenuItem.Title("MODULE"),
                    WorkspaceMenuItem.Option("None · General Task", () =>
                    {
                        WorkspaceTaskDraftSettings.PreferredModuleId = "";
                        RefreshSelection();
                    }, string.IsNullOrEmpty(WorkspaceTaskDraftSettings.PreferredModuleId))
                };
                foreach (var module in WorkspaceModuleTemplateStore.All().Where(x => x.enabled && !x.archived))
                {
                    var selected = module;
                    menu.Add(WorkspaceMenuItem.Option(
                        module.name,
                        () =>
                        {
                            WorkspaceTaskDraftSettings.PreferredModuleId = selected.id;
                            RefreshSelection();
                        },
                        module.id == WorkspaceTaskDraftSettings.PreferredModuleId));
                }
                WorkspacePopupMenu.Show(modules, menu, 310f);
            });
            modules.AddToClassList("ua-task-workbench-picker");
            tools.Add(modules);

            models = WorkspaceTaskDashboard.ActionButton("", () =>
            {
                var catalog = WorkspaceAgentProviderHost.Active as IWorkspaceAgentModelCatalog;
                var availableModels = catalog == null ?
                    (IReadOnlyList<string>)Array.Empty<string>() : catalog.AvailableModels;
                var menu = new List<WorkspaceMenuItem> {
                    WorkspaceMenuItem.Title("MODEL"),
                    WorkspaceMenuItem.Option("Inherit Agent model", () =>
                    {
                        WorkspaceTaskDraftSettings.CustomModel = false;
                        RefreshSelection();
                    }, !WorkspaceTaskDraftSettings.CustomModel)
                };
                foreach (var name in availableModels)
                {
                    var chosen = name;
                    menu.Add(WorkspaceMenuItem.Option(chosen, () =>
                    {
                        WorkspaceTaskDraftSettings.Model = chosen;
                        WorkspaceTaskDraftSettings.CustomModel = true;
                        var effort = WorkspaceTaskDraftSettings.EffectiveEffort;
                        if (!string.IsNullOrWhiteSpace(effort) &&
                            catalog != null &&
                            !catalog.EffortsFor(chosen).Contains(effort))
                        {
                            WorkspaceTaskDraftSettings.Effort = "";
                            WorkspaceTaskDraftSettings.CustomEffort = true;
                        }
                        RefreshSelection();
                    }, WorkspaceTaskDraftSettings.CustomModel &&
                        WorkspaceTaskDraftSettings.Model == chosen));
                }
                if (availableModels.Count == 0)
                    menu.Add(WorkspaceMenuItem.Option(
                        "Model catalog unavailable · Set up Agent", null, enabled: false));
                menu.Add(WorkspaceMenuItem.Divider());
                menu.Add(WorkspaceMenuItem.Title("REASONING EFFORT"));
                var currentModel = WorkspaceTaskDraftSettings.EffectiveModel;
                var inherited = WorkspaceAgentSettings.DefaultEffort;
                var canInherit = string.IsNullOrWhiteSpace(inherited) ||
                    (!string.IsNullOrWhiteSpace(currentModel) &&
                     catalog != null && catalog.EffortsFor(currentModel).Contains(inherited));
                menu.Add(WorkspaceMenuItem.Option("Inherit Agent effort", () =>
                {
                    WorkspaceTaskDraftSettings.CustomEffort = false;
                    RefreshSelection();
                }, !WorkspaceTaskDraftSettings.CustomEffort, canInherit));
                menu.Add(WorkspaceMenuItem.Option("Use model default effort", () =>
                {
                    WorkspaceTaskDraftSettings.Effort = "";
                    WorkspaceTaskDraftSettings.CustomEffort = true;
                    RefreshSelection();
                }, WorkspaceTaskDraftSettings.CustomEffort &&
                    string.IsNullOrWhiteSpace(WorkspaceTaskDraftSettings.Effort)));
                if (!string.IsNullOrWhiteSpace(currentModel) && catalog != null)
                    foreach (var level in catalog.EffortsFor(currentModel))
                    {
                        var chosen = level;
                        menu.Add(WorkspaceMenuItem.Option(chosen, () =>
                        {
                            WorkspaceTaskDraftSettings.Effort = chosen;
                            WorkspaceTaskDraftSettings.CustomEffort = true;
                            RefreshSelection();
                        }, WorkspaceTaskDraftSettings.CustomEffort &&
                            WorkspaceTaskDraftSettings.Effort == chosen));
                    }
                menu.Add(WorkspaceMenuItem.Divider());
                menu.Add(WorkspaceMenuItem.Option("Refresh available models",
                    catalog == null ? (Action)null : catalog.Refresh,
                    enabled: catalog != null && catalog.CanRefresh));
                WorkspacePopupMenu.Show(models, menu, 320f);
            });
            models.AddToClassList("ua-task-workbench-picker");
            models.tooltip = "Model and effort for the next Task; override Agent Defaults.";
            tools.Add(models);
            var activeProvider = WorkspaceAgentProviderHost.Active;
            var modelCapable = activeProvider is IWorkspaceAgentProviderFeatures features &&
                features.SupportsModelSelection &&
                activeProvider is IWorkspaceAgentModelCatalog;
            models.style.display = modelCapable ? DisplayStyle.Flex : DisplayStyle.None;
            root.Add(tools);

            var permission = new VisualElement();
            permission.AddToClassList("ua-task-workbench-permissions");
            permission.Add(WorkspaceTaskDashboard.StyledLabel(
                "Creating a session does not execute work",
                "ua-task-workbench-permission-title"));
            permission.Add(WorkspaceTaskDashboard.StyledLabel(
                "Your requests are saved. Supported Providers can run after explicit plan approval. " +
                "Plans and tool permissions must be reviewed before actions run.",
                "ua-subtle"));
            root.Add(permission);
            root.Add(status);
            var notice = WorkspaceTaskDashboard.StyledLabel(warning ?? "", "ua-amber");
            root.Add(notice);

            var footer = new VisualElement();
            footer.AddToClassList("ua-task-composer-actions");
            footer.Add(WorkspaceTaskDashboard.ActionButton("Cancel", onCancel));
            start = WorkspaceTaskDashboard.ActionButton(
                "Create Task", () =>
            {
                onGoalChanged?.Invoke(input.value);
                onStart?.Invoke();
            }, true);
            footer.Add(start);
            root.Add(footer);

            input.RegisterValueChangedCallback(e =>
            {
                onGoalChanged?.Invoke(e.newValue);
                RefreshSelection();

            });
            RefreshSelection();
            WorkspaceTypography.ApplyTree(root);
            return root;
        }
    }
}
