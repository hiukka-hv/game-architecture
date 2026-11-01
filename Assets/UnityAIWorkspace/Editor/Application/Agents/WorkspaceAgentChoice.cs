using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // A compact full-width picker that shares the Workspace dark popup contract.
    internal sealed class WorkspaceAgentChoice : VisualElement
    {
        private readonly Button button;
        private readonly Action<string> changed;
        private readonly List<string> choices = new List<string>();
        private string selected = "";

        internal WorkspaceAgentChoice(Action<string> onChanged)
        {
            changed = onChanged ?? throw new ArgumentNullException(nameof(onChanged));
            AddToClassList("ua-agent-choice");
            button = new Button(OpenMenu) { text = "Provider default" };
            button.AddToClassList("ua-agent-choice-button");
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            button.style.flexGrow = 1;
            button.style.minWidth = 0;
            Add(button);

            var arrow = new Label("▾") { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("ua-agent-choice-arrow");
            Add(arrow);
            WorkspaceTypography.ApplyTo(button);
            WorkspaceTypography.ApplyTo(arrow);
        }

        internal void SetChoices(IEnumerable<string> options, string value)
        {
            choices.Clear();
            if (options != null)
                foreach (var item in options)
                    if (!string.IsNullOrWhiteSpace(item) && !choices.Contains(item))
                        choices.Add(item);
            selected = choices.Contains(value) ? value :
                choices.Count > 0 ? choices[0] : "";
            button.text = selected;
        }

        internal string Value => selected;

        private void OpenMenu()
        {
            if (!enabledInHierarchy || choices.Count == 0) return;
            var options = new List<WorkspaceMenuItem>();
            foreach (var value in choices)
            {
                var captured = value;
                options.Add(WorkspaceMenuItem.Option(captured, () =>
                {
                    if (!enabledInHierarchy || captured == selected) return;
                    selected = captured;
                    button.text = captured;
                    changed(captured);
                }, selected == captured));
            }
            var width = resolvedStyle.width;
            WorkspacePopupMenu.Show(this, options,
                float.IsNaN(width) || width < 160f ? 280f : width);
        }
    }
}
