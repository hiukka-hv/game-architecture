using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // One dark, bounded menu for Workspace selectors and context actions.
    // No Unity GenericMenu or host OS popup is used by consumers.
    internal sealed class WorkspaceMenuItem
    {
        internal readonly string Label;
        internal readonly Action Action;
        internal readonly bool Selected;
        internal readonly bool Enabled;
        internal readonly bool Header;
        internal readonly bool Separator;

        private WorkspaceMenuItem(string label, Action action, bool selected,
            bool enabled, bool header, bool separator)
        {
            Label = label;
            Action = action;
            Selected = selected;
            Enabled = enabled;
            Header = header;
            Separator = separator;
        }

        internal static WorkspaceMenuItem Option(string label, Action action,
            bool selected = false, bool enabled = true) =>
            new WorkspaceMenuItem(label, action, selected, enabled, false, false);

        internal static WorkspaceMenuItem Title(string label) =>
            new WorkspaceMenuItem(label, null, false, false, true, false);

        internal static WorkspaceMenuItem Divider() =>
            new WorkspaceMenuItem("", null, false, false, false, true);
    }

    internal static class WorkspacePopupMenu
    {
        private static VisualElement activeOverlay;

        internal static void Show(VisualElement anchor,
            IReadOnlyList<WorkspaceMenuItem> options, float preferredWidth = 296f)
        {
            Close();
            if (anchor == null || anchor.panel == null ||
                options == null || options.Count == 0) return;
            var host = FindHost(anchor);
            if (host == null || host.panel == null) return;
            var area = host.worldBound;
            var origin = anchor.worldBound;
            if (area.width <= 0 || area.height <= 0) return;

            var overlay = new VisualElement();
            overlay.AddToClassList("ua-popup-overlay");
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.right = 0;
            overlay.style.top = 0;
            overlay.style.bottom = 0;
            overlay.focusable = true;
            overlay.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Escape) return;
                Close();
                e.StopPropagation();
            });

            var backdrop = new VisualElement();
            backdrop.AddToClassList("ua-popup-backdrop");
            backdrop.RegisterCallback<PointerDownEvent>(e =>
            {
                Close();
                e.StopPropagation();
            });
            overlay.Add(backdrop);

            var menu = new VisualElement();
            menu.AddToClassList("ua-popup-menu");
            const float inset = 10f;
            var width = Mathf.Min(Mathf.Max(220f, preferredWidth), area.width - 2f * inset);
            width = Mathf.Max(140f, width);
            var left = Mathf.Clamp(origin.xMin - area.xMin,
                inset, Mathf.Max(inset, area.width - width - inset));
            var estimatedHeight = 12f;
            foreach (var option in options)
                estimatedHeight += option.Separator ? 9f : option.Header ? 28f : 36f;
            var height = Mathf.Min(estimatedHeight, area.height - 2f * inset, 390f);
            height = Mathf.Max(70f, height);
            var availableBelow = area.yMax - origin.yMax - inset;
            var availableAbove = origin.yMin - area.yMin - inset;
            var showAbove = availableAbove > availableBelow && height > availableBelow;
            var top = showAbove
                ? origin.yMin - area.yMin - height - 4f
                : origin.yMax - area.yMin + 4f;
            top = Mathf.Clamp(top, inset,
                Mathf.Max(inset, area.height - height - inset));
            menu.style.left = left;
            menu.style.top = top;
            menu.style.width = width;
            menu.style.height = height;

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("ua-popup-list");
            foreach (var option in options)
            {
                if (option.Separator)
                {
                    var line = new VisualElement();
                    line.AddToClassList("ua-popup-divider");
                    scroll.Add(line);
                }
                else if (option.Header)
                {
                    var heading = WorkspaceTaskDashboard.StyledLabel(option.Label,
                        "ua-popup-heading");
                    scroll.Add(heading);
                }
                else
                {
                    var selected = option.Selected;
                    var choice = option;
                    var row = new Button(() =>
                    {
                        if (!choice.Enabled) return;
                        Close();
                        choice.Action?.Invoke();
                    });
                    row.AddToClassList("ua-popup-item");
                    if (selected) row.AddToClassList("ua-popup-item-selected");
                    if (!option.Enabled) row.AddToClassList("ua-popup-item-disabled");
                    var marker = WorkspaceTaskDashboard.StyledLabel(
                        selected ? "✓" : "", "ua-popup-check");
                    marker.pickingMode = PickingMode.Ignore;
                    row.Add(marker);
                    var label = WorkspaceTaskDashboard.StyledLabel(
                        option.Label, "ua-popup-item-text");
                    label.pickingMode = PickingMode.Ignore;
                    row.Add(label);
                    row.SetEnabled(option.Enabled);
                    scroll.Add(row);
                }
            }
            menu.Add(scroll);
            overlay.Add(menu);
            activeOverlay = overlay;
            host.Add(overlay);
            WorkspaceTypography.ApplyTree(overlay);
            overlay.Focus();
            overlay.RegisterCallback<DetachFromPanelEvent>(e =>
            {
                if (ReferenceEquals(activeOverlay, overlay))
                    activeOverlay = null;
            });
        }

        internal static void Close()
        {
            var previous = activeOverlay;
            activeOverlay = null;
            previous?.RemoveFromHierarchy();
        }

        private static VisualElement FindHost(VisualElement anchor)
        {
            for (var node = anchor; node != null; node = node.parent)
                if (node.ClassListContains("ua-root")) return node;
            return null;
        }
    }
}
