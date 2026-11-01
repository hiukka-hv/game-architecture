using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Shared non-blocking themed modal for UI Toolkit pages.
    // Confirmation must run only from the primary button, never on dismiss.
    internal static class WorkspaceDialog
    {
        private static VisualElement active;

        internal static void Confirm(VisualElement anchor, string title,
            string message, string confirmText, Action onConfirm,
            string cancelText = "Cancel", bool destructive = false)
        {
            Show(anchor, title, message, confirmText, onConfirm, cancelText,
                destructive);
        }

        internal static void Alert(VisualElement anchor, string title,
            string message)
        {
            Show(anchor, title, message, "OK", null, null, false);
        }

        private static void Show(VisualElement anchor, string title,
            string message, string confirmText, Action onConfirm,
            string cancelText, bool destructive)
        {
            Close();
            if (anchor == null || anchor.panel == null) return;
            var host = FindHost(anchor);
            if (host == null) return;

            var overlay = new VisualElement();
            overlay.AddToClassList("ua-confirm-overlay");
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.right = 0;
            overlay.style.top = 0;
            overlay.style.bottom = 0;
            overlay.style.backgroundColor = new Color(0.015f, 0.03f, 0.055f, 0.83f);
            overlay.style.flexDirection = FlexDirection.Column;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.style.paddingLeft = 14;
            overlay.style.paddingRight = 14;
            overlay.focusable = true;
            overlay.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape) return;
                Close();
                evt.StopPropagation();
            });
            var backdrop = new VisualElement();
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.top = 0;
            backdrop.style.right = 0;
            backdrop.style.bottom = 0;
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                Close();
                evt.StopPropagation();
            });
            overlay.Add(backdrop);
            var panel = new VisualElement();
            panel.AddToClassList("ua-confirm-panel");
            panel.style.width = Length.Percent(100);
            panel.style.maxWidth = 440;
            panel.style.minWidth = 0;
            panel.style.backgroundColor = new Color(0.085f, 0.15f, 0.22f);
            panel.style.borderTopWidth = 1;
            panel.style.borderBottomWidth = 1;
            panel.style.borderLeftWidth = 1;
            panel.style.borderRightWidth = 1;
            panel.style.borderTopColor = new Color(0.24f, 0.35f, 0.46f);
            panel.style.borderBottomColor = new Color(0.24f, 0.35f, 0.46f);
            panel.style.borderLeftColor = new Color(0.24f, 0.35f, 0.46f);
            panel.style.borderRightColor = new Color(0.24f, 0.35f, 0.46f);
            panel.style.borderTopLeftRadius = 10;
            panel.style.borderTopRightRadius = 10;
            panel.style.borderBottomLeftRadius = 10;
            panel.style.borderBottomRightRadius = 10;
            panel.style.paddingTop = 20;
            panel.style.paddingBottom = 20;
            panel.style.paddingLeft = 22;
            panel.style.paddingRight = 22;
            var heading = WorkspaceTaskDashboard.StyledLabel(title, "ua-section-title");
            heading.style.whiteSpace = WhiteSpace.Normal;
            heading.style.marginBottom = 12;
            panel.Add(heading);
            var text = WorkspaceTaskDashboard.StyledLabel(message, "ua-small");
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginBottom = 18;
            panel.Add(text);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.flexWrap = Wrap.Wrap;
            actions.style.justifyContent = Justify.FlexEnd;
            if (!string.IsNullOrWhiteSpace(cancelText))
            {
                var cancel = WorkspaceTaskDashboard.ActionButton(cancelText, Close);
                cancel.style.marginRight = 8;
                actions.Add(cancel);
            }
            var primary = WorkspaceTaskDashboard.ActionButton(confirmText, () =>
            {
                Close();
                onConfirm?.Invoke();
            }, true);
            if (destructive)
                primary.style.backgroundColor = new Color(0.71f, 0.19f, 0.23f);
            actions.Add(primary);
            panel.Add(actions);
            overlay.Add(panel);
            active = overlay;
            host.Add(overlay);
            WorkspaceTypography.ApplyTree(overlay);
            overlay.Focus();
            overlay.RegisterCallback<DetachFromPanelEvent>(evt =>
            {
                if (ReferenceEquals(active, overlay)) active = null;
            });
        }

        internal static void Close()
        {
            var old = active;
            active = null;
            old?.RemoveFromHierarchy();
        }

        private static VisualElement FindHost(VisualElement element)
        {
            for (var node = element; node != null; node = node.parent)
                if (node.ClassListContains("ua-root")) return node;
            return null;
        }
    }
}
