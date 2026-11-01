using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Replaces OS-drawn UI Toolkit tooltips with one EditorWindow-scoped, non-interactive card.
    // Existing VisualElement.tooltip strings remain the only source of help content.
    internal sealed class WorkspaceTooltipLayer : IDisposable
    {
        private const int HoverDelayMs = 420;
        private const int MaximumContentLength = 280;
        private const float MaximumCardWidth = 310f;
        private const float EdgeMargin = 12f;

        private readonly VisualElement root;
        private readonly VisualElement card;
        private readonly Label heading;
        private readonly Label description;
        private IVisualElementScheduledItem pendingShow;
        private VisualElement activeSource;
        private string activeText;
        private Vector2 pointerPosition;
        private bool showing;
        private bool disposed;

        internal WorkspaceTooltipLayer(VisualElement rootElement)
        {
            root = rootElement ?? throw new ArgumentNullException(nameof(rootElement));
            card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("ua-hover-tooltip");
            card.style.display = DisplayStyle.None;
            card.style.position = Position.Absolute;

            var accent = new VisualElement { pickingMode = PickingMode.Ignore };
            accent.AddToClassList("ua-hover-tooltip-accent");
            card.Add(accent);

            var content = new VisualElement { pickingMode = PickingMode.Ignore };
            content.AddToClassList("ua-hover-tooltip-content");
            heading = new Label { pickingMode = PickingMode.Ignore };
            heading.AddToClassList("ua-hover-tooltip-heading");
            description = new Label { pickingMode = PickingMode.Ignore };
            description.AddToClassList("ua-hover-tooltip-description");
            content.Add(heading);
            content.Add(description);
            card.Add(content);
            root.Add(card);
            WorkspaceTypography.ApplyTree(card);

            root.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            root.RegisterCallback<MouseLeaveEvent>(OnMouseLeave);
            root.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            root.RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            // TooltipEvent is Editor-only and is cancellable. Intercept before any
            // VisualElement.tooltip default handler to prevent the native grey popup.
            root.RegisterCallback<TooltipEvent>(SuppressNativeTooltip, TrickleDown.TrickleDown);
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (disposed || !(evt.target is VisualElement element)) return;
            pointerPosition = root.WorldToLocal(new Vector2(evt.position.x, evt.position.y));
            var source = FindTooltipSource(element);
            var text = source == null ? null : source.tooltip;
            if (string.IsNullOrWhiteSpace(text))
            {
                Hide();
                return;
            }

            if (source == activeSource && string.Equals(text, activeText, StringComparison.Ordinal))
                return;

            Hide();
            activeSource = source;
            activeText = text;
            pendingShow = root.schedule.Execute(ShowIfHovered);
            pendingShow.ExecuteLater(HoverDelayMs);
        }

        private VisualElement FindTooltipSource(VisualElement element)
        {
            for (var current = element; current != null && current != root; current = current.parent)
            {
                if (current == card) return null;
                if (!string.IsNullOrWhiteSpace(current.tooltip)) return current;
            }
            return null;
        }

        private void ShowIfHovered()
        {
            pendingShow = null;
            if (disposed || activeSource == null || activeSource.panel == null ||
                string.IsNullOrWhiteSpace(activeText) || root.panel == null) return;

            heading.text = GetHeading(activeSource);
            description.text = Shorten(activeText);
            card.style.width = Mathf.Min(MaximumCardWidth,
                Mathf.Max(180f, root.resolvedStyle.width - EdgeMargin * 2f));
            card.style.display = DisplayStyle.Flex;
            showing = true;
            PositionCard();
            root.schedule.Execute(() =>
            {
                if (!disposed && showing) PositionCard();
            }).ExecuteLater(1);
        }

        private static string GetHeading(VisualElement source)
        {
            if (source is Button button && !string.IsNullOrWhiteSpace(button.text))
                return Shorten(button.text, 44);
            if (source is TextField field)
                return string.IsNullOrWhiteSpace(field.label) ? "SEARCH / INPUT" :
                    Shorten(field.label, 44);
            if (source is Foldout foldout && !string.IsNullOrWhiteSpace(foldout.text))
                return Shorten(foldout.text, 44);
            return "QUICK TIP";
        }

        private static string Shorten(string value, int limit = MaximumContentLength)
        {
            var text = (value ?? "").Trim();
            return text.Length <= limit ? text : text.Substring(0, limit - 1).TrimEnd() + "…";
        }

        private void PositionCard()
        {
            var width = root.resolvedStyle.width;
            var height = root.resolvedStyle.height;
            if (float.IsNaN(width) || float.IsNaN(height) || width <= 0 || height <= 0)
                return;

            var cardWidth = card.resolvedStyle.width;
            var cardHeight = card.resolvedStyle.height;
            if (float.IsNaN(cardWidth) || cardWidth <= 0) cardWidth = MaximumCardWidth;
            if (float.IsNaN(cardHeight) || cardHeight <= 0) cardHeight = 100f;

            var x = Mathf.Clamp(pointerPosition.x + 14f,
                EdgeMargin, Mathf.Max(EdgeMargin, width - cardWidth - EdgeMargin));
            var y = pointerPosition.y + 20f;
            if (y + cardHeight + EdgeMargin > height)
                y = pointerPosition.y - cardHeight - 12f;
            y = Mathf.Clamp(y, EdgeMargin,
                Mathf.Max(EdgeMargin, height - cardHeight - EdgeMargin));
            card.style.left = x;
            card.style.top = y;
        }

        private void SuppressNativeTooltip(TooltipEvent evt)
        {
            if (disposed) return;
            evt.tooltip = string.Empty;
            evt.StopImmediatePropagation();
        }

        private void OnMouseLeave(MouseLeaveEvent evt) => Hide();
        private void OnPointerDown(PointerDownEvent evt) => Hide();
        private void OnWheel(WheelEvent evt) => Hide();

        private void Hide()
        {
            pendingShow?.Pause();
            pendingShow = null;
            activeSource = null;
            activeText = null;
            if (!showing) return;
            showing = false;
            card.style.display = DisplayStyle.None;
        }

        public void Dispose()
        {
            if (disposed) return;
            Hide();
            disposed = true;
            root.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            root.UnregisterCallback<MouseLeaveEvent>(OnMouseLeave);
            root.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            root.UnregisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            root.UnregisterCallback<TooltipEvent>(SuppressNativeTooltip, TrickleDown.TrickleDown);
            card.RemoveFromHierarchy();
        }
    }
}
