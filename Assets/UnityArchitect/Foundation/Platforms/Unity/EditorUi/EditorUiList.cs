using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    public static class EditorUiList
    {
        public readonly struct RowLayout
        {
            public RowLayout(
                Rect bounds,
                Rect selection,
                Rect primary,
                Rect secondary,
                Rect badge)
            {
                Bounds = bounds;
                Selection = selection;
                Primary = primary;
                Secondary = secondary;
                Badge = badge;
            }

            public Rect Bounds { get; }

            public Rect Selection { get; }

            public Rect Primary { get; }

            public Rect Secondary { get; }

            public Rect Badge { get; }
        }

        private static readonly GUILayoutOption[] EmptyOptions =
            Array.Empty<GUILayoutOption>();

        private static readonly GUIContent SharedTooltip = new GUIContent();

        public static float GetRowHeight(bool hasSecondary)
        {
            return hasSecondary
                ? EditorUiMetrics.ListTwoLineHeight
                : EditorUiMetrics.ListSingleLineHeight;
        }

        public static RowLayout CalculateRowLayout(
            Rect position,
            float lineHeight,
            bool hasSecondary,
            float badgeWidth = 0f)
        {
            float width = Mathf.Max(0f, position.width);
            float height = GetRowHeight(hasSecondary);
            Rect bounds = new Rect(position.x, position.y, width, height);
            Rect selection = new Rect(
                bounds.x + Mathf.Min(1f, width),
                bounds.y + 1f,
                Mathf.Min(
                    EditorUiMetrics.ListSelectionBarWidth,
                    Mathf.Max(0f, width - 2f)),
                Mathf.Max(0f, height - 2f));
            float contentX = Mathf.Min(
                bounds.xMax,
                selection.xMax +
                EditorUiMetrics.ListHorizontalPadding);
            float availableWidth = Mathf.Max(0f, bounds.xMax - contentX -
                EditorUiMetrics.ListHorizontalPadding);
            float resolvedBadgeWidth = Mathf.Clamp(
                badgeWidth,
                0f,
                Mathf.Min(
                    EditorUiMetrics.ListMaximumBadgeWidth,
                    Mathf.Max(
                        0f,
                        availableWidth -
                        Mathf.Min(
                            EditorUiMetrics.ListMinimumPrimaryWidth,
                            availableWidth) -
                        EditorUiMetrics.InnerSpacing)));
            float badgeSpacing = resolvedBadgeWidth > 0f
                ? EditorUiMetrics.InnerSpacing
                : 0f;
            float textWidth = Mathf.Max(
                0f,
                availableWidth - resolvedBadgeWidth - badgeSpacing);
            float maximumLineHeight = hasSecondary
                ? Mathf.Max(
                    0f,
                    (height - EditorUiMetrics.ListVerticalPadding * 2f) /
                    2f)
                : height;
            float resolvedLineHeight = Mathf.Clamp(
                lineHeight,
                0f,
                maximumLineHeight);
            float primaryY = hasSecondary
                ? bounds.y + EditorUiMetrics.ListVerticalPadding
                : bounds.y + (height - resolvedLineHeight) * 0.5f;
            Rect primary = new Rect(
                contentX,
                primaryY,
                textWidth,
                resolvedLineHeight);
            Rect secondary = hasSecondary
                ? new Rect(
                    contentX,
                    primary.yMax,
                    textWidth,
                    resolvedLineHeight)
                : new Rect(contentX, primary.yMax, textWidth, 0f);
            Rect badge = resolvedBadgeWidth > 0f
                ? new Rect(
                    bounds.xMax - EditorUiMetrics.ListHorizontalPadding -
                    resolvedBadgeWidth,
                    bounds.y + (height - resolvedLineHeight) * 0.5f,
                    resolvedBadgeWidth,
                    resolvedLineHeight)
                : new Rect(bounds.xMax, bounds.y, 0f, 0f);
            return new RowLayout(
                bounds,
                selection,
                primary,
                secondary,
                badge);
        }

        public static bool SelectableRow(
            GUIContent primary,
            GUIContent secondary,
            GUIContent badge,
            bool isSelected,
            bool isEnabled = true)
        {
            bool hasSecondary =
                secondary != null &&
                !string.IsNullOrWhiteSpace(secondary.text);
            float height = GetRowHeight(hasSecondary);
            Rect position = GUILayoutUtility.GetRect(
                0f,
                float.MaxValue,
                height,
                height,
                EmptyOptions);
            return DrawSelectableRow(
                position,
                primary,
                secondary,
                badge,
                isSelected,
                isEnabled);
        }

        public static bool DrawSelectableRow(
            Rect position,
            GUIContent primary,
            GUIContent secondary,
            GUIContent badge,
            bool isSelected,
            bool isEnabled = true)
        {
            bool hasSecondary =
                secondary != null &&
                !string.IsNullOrWhiteSpace(secondary.text);
            float badgeWidth = badge == null ||
                               string.IsNullOrWhiteSpace(badge.text)
                ? 0f
                : EditorUiStyles.ListBadge.CalcSize(badge).x;
            RowLayout layout = CalculateRowLayout(
                position,
                EditorGUIUtility.singleLineHeight,
                hasSecondary,
                badgeWidth);

            // GUI.Box allocates a control ID even when it does not paint.
            // Keep that allocation identical for input and repaint events so
            // text fields drawn after the list retain their caret/selection.
            GUI.Box(
                layout.Bounds,
                GUIContent.none,
                EditorStyles.helpBox);
            if (Event.current.type == EventType.Repaint)
            {
                if (isSelected)
                {
                    Rect fill = new Rect(
                        layout.Bounds.x + 1f,
                        layout.Bounds.y + 1f,
                        Mathf.Max(0f, layout.Bounds.width - 2f),
                        Mathf.Max(0f, layout.Bounds.height - 2f));
                    EditorGUI.DrawRect(
                        fill,
                        EditorUiStyles.SelectionFillColor);
                    EditorGUI.DrawRect(
                        layout.Selection,
                        EditorUiStyles.SelectionAccentColor);
                }
            }

            GUI.Label(
                layout.Primary,
                primary ?? GUIContent.none,
                EditorUiStyles.ListPrimary);
            if (hasSecondary)
            {
                GUI.Label(
                    layout.Secondary,
                    secondary,
                    EditorUiStyles.ListSecondary);
            }

            if (layout.Badge.width > 0f)
            {
                GUI.Label(layout.Badge, badge, EditorUiStyles.ListBadge);
            }

            string tooltip = primary?.tooltip;
            if (string.IsNullOrWhiteSpace(tooltip))
            {
                tooltip = secondary?.tooltip;
            }
            if (string.IsNullOrWhiteSpace(tooltip))
            {
                tooltip = badge?.tooltip;
            }

            SharedTooltip.text = string.Empty;
            SharedTooltip.tooltip = tooltip ?? string.Empty;
            SharedTooltip.image = null;

            EditorGUIUtility.AddCursorRect(
                layout.Bounds,
                isEnabled ? MouseCursor.Link : MouseCursor.Arrow);
            using (new EditorGUI.DisabledScope(!isEnabled))
            {
                return GUI.Button(
                    layout.Bounds,
                    SharedTooltip,
                    GUIStyle.none);
            }
        }

        public sealed class SearchFilter<T>
        {
            private static readonly IReadOnlyList<T> EmptySource =
                Array.Empty<T>();

            private readonly Func<T, string, bool> _matchesSearch;
            private readonly List<int> _visibleIndices = new List<int>();
            private readonly ReadOnlyCollection<int> _readOnlyIndices;
            private IReadOnlyList<T> _source;
            private string _rawSearch;
            private string _search;
            private int _sourceCount;
            private int _sourceVersion;
            private bool _isValid;

            public SearchFilter(Func<T, string, bool> matchesSearch)
            {
                _matchesSearch = matchesSearch ??
                    throw new ArgumentNullException(nameof(matchesSearch));
                _readOnlyIndices = _visibleIndices.AsReadOnly();
            }

            public int Generation { get; private set; }

            public IReadOnlyList<int> GetVisibleIndices(
                IReadOnlyList<T> source,
                string search,
                int sourceVersion = 0)
            {
                IReadOnlyList<T> resolvedSource = source ?? EmptySource;
                string rawSearch = search ?? string.Empty;
                if (_isValid &&
                    ReferenceEquals(_source, resolvedSource) &&
                    _sourceCount == resolvedSource.Count &&
                    _sourceVersion == sourceVersion &&
                    string.Equals(
                        _rawSearch,
                        rawSearch,
                        StringComparison.Ordinal))
                {
                    return _readOnlyIndices;
                }

                string resolvedSearch = rawSearch.Trim();
                if (_isValid &&
                    ReferenceEquals(_source, resolvedSource) &&
                    _sourceCount == resolvedSource.Count &&
                    _sourceVersion == sourceVersion &&
                    string.Equals(
                        _search,
                        resolvedSearch,
                        StringComparison.Ordinal))
                {
                    _rawSearch = rawSearch;
                    return _readOnlyIndices;
                }

                _isValid = false;
                _visibleIndices.Clear();
                for (int index = 0; index < resolvedSource.Count; index++)
                {
                    if (resolvedSearch.Length == 0 ||
                        _matchesSearch(
                            resolvedSource[index],
                            resolvedSearch))
                    {
                        _visibleIndices.Add(index);
                    }
                }

                _source = resolvedSource;
                _sourceCount = resolvedSource.Count;
                _sourceVersion = sourceVersion;
                _rawSearch = rawSearch;
                _search = resolvedSearch;
                _isValid = true;
                Generation++;
                return _readOnlyIndices;
            }

            public void Invalidate()
            {
                _isValid = false;
            }
        }
    }
}
