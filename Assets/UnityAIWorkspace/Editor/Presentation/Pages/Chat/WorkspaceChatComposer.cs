using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Model / effort are picked directly from the composer, as in coding assistants.
    // Choosing a custom value is the override; no separate toggle or settings panel.
    internal sealed class WorkspaceChatComposer
    {
        private readonly Action<string> send;
        private readonly Action stop;
        private readonly Action openAgent;
        private readonly VisualElement root = new VisualElement();
        private TextField draftField;
        private Button pickerButton, sendButton, stopButton;
        private Label warning;
        private string draft = WorkspaceChatController.Draft;

        internal WorkspaceChatComposer(Action<string> sendMessage,
            Action stopMessage, Action navigateToAgent)
        {
            send = sendMessage ?? throw new ArgumentNullException(nameof(sendMessage));
            stop = stopMessage ?? throw new ArgumentNullException(nameof(stopMessage));
            openAgent = navigateToAgent ?? throw new ArgumentNullException(nameof(navigateToAgent));
        }

        internal VisualElement Build()
        {
            root.AddToClassList("ua-chat-composer");

            draftField = new TextField { multiline = true };
            draftField.AddToClassList("ua-chat-draft");
            draftField.AddToClassList("ua-workspace-input-multiline");
            draftField.textEdition.placeholder = "Ask about your Unity project...";
            draftField.tooltip = "Ask about Unity scripts, scenes or systems. Ctrl+Enter sends.";
            draftField.SetValueWithoutNotify(draft);
            draftField.RegisterValueChangedCallback(e =>
            {
                draft = e.newValue ?? "";
                WorkspaceChatController.Draft = draft;
                Refresh();
            });
            draftField.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return && (e.ctrlKey || e.commandKey))
                {
                    SendDraft();
                    e.StopPropagation();
                }
            });
            root.Add(draftField);

            var footer = new VisualElement();
            footer.AddToClassList("ua-chat-composer-footer");
            var left = new VisualElement();
            left.AddToClassList("ua-chat-picker-area");
            pickerButton = WorkspaceTaskDashboard.ActionButton("", OpenPicker);
            pickerButton.AddToClassList("ua-chat-picker-button");
            pickerButton.tooltip = "Choose the model and reasoning effort for Chat";
            left.Add(pickerButton);
            left.Add(WorkspaceTaskDashboard.StyledLabel(
                "Read-only", "ua-chat-readonly-label"));
            footer.Add(left);

            var actions = new VisualElement();
            actions.AddToClassList("ua-chat-composer-actions");
            stopButton = WorkspaceTaskDashboard.ActionButton("Stop", stop);
            stopButton.AddToClassList("ua-chat-stop");
            actions.Add(stopButton);
            sendButton = WorkspaceTaskDashboard.ActionButton("Send", SendDraft, true);
            sendButton.AddToClassList("ua-chat-send");
            actions.Add(sendButton);
            footer.Add(actions);
            root.Add(footer);

            warning = WorkspaceTaskDashboard.StyledLabel("", "ua-agent-notice");
            warning.style.display = DisplayStyle.None;
            root.Add(warning);
            WorkspaceTypography.ApplyTree(root);
            Refresh();
            return root;
        }

        private void OpenPicker()
        {
            var active = WorkspaceAgentProviderHost.Active;
            if (!(active is IWorkspaceAgentProviderFeatures features) ||
                !features.SupportsModelSelection ||
                !(active is IWorkspaceAgentModelCatalog catalog))
                return;
            if (WorkspaceChatController.Busy || WorkspaceAgentTurnRunner.Busy)
                return;

            var options = new List<WorkspaceMenuItem>
            {
                WorkspaceMenuItem.Title("MODEL"),
                WorkspaceMenuItem.Option("Inherit Agent model",
                    () => ChooseModel(null), !WorkspaceChatController.OverrideModel),
                WorkspaceMenuItem.Option("Use Provider default model",
                    () => ChooseModel(""),
                    WorkspaceChatController.OverrideModel &&
                    string.IsNullOrWhiteSpace(WorkspaceChatController.ChatModel))
            };
            foreach (var model in catalog.AvailableModels)
            {
                var selectedModel = model;
                options.Add(WorkspaceMenuItem.Option(selectedModel,
                    () => ChooseModel(selectedModel),
                    WorkspaceChatController.OverrideModel &&
                    string.Equals(WorkspaceChatController.ChatModel, selectedModel,
                        StringComparison.Ordinal)));
            }
            if (catalog.AvailableModels.Count == 0)
            {
                options.Add(WorkspaceMenuItem.Option(
                    active.CanStartTurn ? "Model catalog unavailable" :
                        "Connect Agent to load models…",
                    active.CanStartTurn ? (Action)null : openAgent,
                    enabled: !active.CanStartTurn));
            }

            options.Add(WorkspaceMenuItem.Divider());
            options.Add(WorkspaceMenuItem.Title("REASONING EFFORT"));
            var currentModel = WorkspaceChatController.EffectiveModel;
            var inheritedEffort = WorkspaceAgentSettings.DefaultEffort;
            var canInheritEffort = string.IsNullOrWhiteSpace(inheritedEffort) ||
                (!string.IsNullOrWhiteSpace(currentModel) &&
                 catalog.EffortsFor(currentModel).Contains(inheritedEffort));
            options.Add(WorkspaceMenuItem.Option(
                canInheritEffort ? "Inherit Agent effort" :
                    "Agent effort is unsupported by selected model",
                canInheritEffort ? (Action)(() => ChooseEffort(null)) : null,
                !WorkspaceChatController.OverrideEffort && canInheritEffort,
                canInheritEffort));
            options.Add(WorkspaceMenuItem.Option("Use model default effort",
                () => ChooseEffort(""),
                WorkspaceChatController.OverrideEffort &&
                string.IsNullOrWhiteSpace(WorkspaceChatController.ChatEffort)));

            if (!string.IsNullOrWhiteSpace(currentModel))
            {
                var supported = catalog.EffortsFor(currentModel);
                foreach (var effort in supported)
                {
                    var selectedEffort = effort;
                    options.Add(WorkspaceMenuItem.Option(selectedEffort,
                        () => ChooseEffort(selectedEffort),
                        WorkspaceChatController.OverrideEffort &&
                        string.Equals(WorkspaceChatController.ChatEffort,
                            selectedEffort, StringComparison.Ordinal)));
                }
                if (supported.Count == 0)
                    options.Add(WorkspaceMenuItem.Option(
                        "No configurable effort for this model", null, enabled: false));
            }
            else
                options.Add(WorkspaceMenuItem.Option(
                    "Choose a supported model first", null, enabled: false));

            options.Add(WorkspaceMenuItem.Divider());
            options.Add(WorkspaceMenuItem.Option("Refresh available models",
                catalog.Refresh, enabled: catalog.CanRefresh));
            WorkspacePopupMenu.Show(pickerButton, options, 320f);
        }

        private static void ChooseModel(string selected)
        {
            if (WorkspaceChatController.Busy || WorkspaceAgentTurnRunner.Busy) return;
            if (selected == null)
            {
                WorkspaceChatController.OverrideModel = false;
            }
            else
            {
                // Empty explicit override means the native Provider default.
                // Do not overwrite shared Agent defaults or other modules.
                WorkspaceChatController.ChatModel = selected;
                WorkspaceChatController.OverrideModel = true;
            }
            // Keep a valid effort. If the inherited effort is unsupported,
            // fall back to this model's own default, without a second user action.
            var effectiveModel = WorkspaceChatController.EffectiveModel;
            var effort = WorkspaceChatController.EffectiveEffort;
            var catalog = WorkspaceAgentProviderHost.Active as IWorkspaceAgentModelCatalog;
            if (!string.IsNullOrWhiteSpace(effort) &&
                (string.IsNullOrWhiteSpace(effectiveModel) ||
                 catalog == null || !catalog.EffortsFor(effectiveModel).Contains(effort)))
            {
                WorkspaceChatController.ChatEffort = "";
                WorkspaceChatController.OverrideEffort = true;
            }
        }

        private static void ChooseEffort(string selected)
        {
            if (WorkspaceChatController.Busy || WorkspaceAgentTurnRunner.Busy) return;
            if (selected == null)
            {
                WorkspaceChatController.OverrideEffort = false;
                return;
            }
            if (selected.Length == 0)
            {
                WorkspaceChatController.ChatEffort = "";
                WorkspaceChatController.OverrideEffort = true;
                return;
            }
            var model = WorkspaceChatController.EffectiveModel;
            var catalog = WorkspaceAgentProviderHost.Active as IWorkspaceAgentModelCatalog;
            if (string.IsNullOrWhiteSpace(model) ||
                catalog == null || !catalog.EffortsFor(model).Contains(selected)) return;
            WorkspaceChatController.ChatEffort = selected;
            WorkspaceChatController.OverrideEffort = true;
        }

        private void SendDraft()
        {
            if (string.IsNullOrWhiteSpace(draft)) return;
            try
            {
                send(draft);
                draft = "";
                WorkspaceChatController.Draft = "";
                draftField.SetValueWithoutNotify("");
                warning.text = "";
                warning.style.display = DisplayStyle.None;
            }
            catch (Exception ex)
            {
                warning.text = ex.Message;
                warning.style.display = DisplayStyle.Flex;
            }
            Refresh();
        }

        internal void Refresh(bool force = false)
        {
            if (sendButton == null) return;
            // Recover the unsent draft if Knowledge preparation was cancelled
            // or blocked after the original Send button cleared its field.
            if (!WorkspaceChatController.Busy && string.IsNullOrEmpty(draft) &&
                !string.IsNullOrEmpty(WorkspaceChatController.Draft))
            {
                draft = WorkspaceChatController.Draft;
                draftField.SetValueWithoutNotify(draft);
            }
            var model = WorkspaceChatController.EffectiveModel;
            var effort = WorkspaceChatController.EffectiveEffort;
            var modelLabel = string.IsNullOrWhiteSpace(model) ?
                (WorkspaceChatController.OverrideModel ?
                    "Provider default" : "Agent default") : model;
            var effortLabel = string.IsNullOrWhiteSpace(effort) ?
                "Default" : effort;
            var active = WorkspaceAgentProviderHost.Active;
            var providerModel = active is IWorkspaceAgentProviderFeatures features &&
                features.SupportsModelSelection &&
                active is IWorkspaceAgentModelCatalog;
            pickerButton.text = providerModel ?
                modelLabel + " · " + effortLabel + "  ▾" :
                "Agent model managed by runtime";
            pickerButton.SetEnabled(providerModel && !WorkspaceChatController.Busy &&
                !WorkspaceAgentTurnRunner.Busy);
            sendButton.SetEnabled(!WorkspaceChatController.Busy &&
                WorkspaceChatController.Ready && !string.IsNullOrWhiteSpace(draft));
            stopButton.style.display = WorkspaceChatController.Busy ?
                DisplayStyle.Flex : DisplayStyle.None;
            draftField.SetEnabled(!WorkspaceChatController.Busy);
        }
    }
}
