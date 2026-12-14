using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    /// <summary>
    /// Base for popup pickers that list searchable options. It owns the shared frame: Escape to close, header,
    /// optional error banner, search box, scrolling, the empty-result message, and the guarded select-and-close step.
    /// Derived pickers supply the option list, the match rule, and how one option is drawn.
    /// </summary>
    /// <typeparam name="TOption">Option type shown in the list.</typeparam>
    public abstract class EditorUiSearchPopup<TOption> : PopupWindowContent
    {
        private readonly IReadOnlyList<TOption> _options;
        private readonly EditorUiList.SearchFilter<TOption> _searchFilter;
        private string _search = string.Empty;
        private Vector2 _scroll;

        /// <summary>
        /// Creates the popup content.
        /// </summary>
        /// <param name="options">Options to list; null is treated as empty.</param>
        /// <param name="matchesSearch">Returns whether an option matches a non-empty search text.</param>
        protected EditorUiSearchPopup(IReadOnlyList<TOption> options, Func<TOption, string, bool> matchesSearch)
        {
            _options = options ?? Array.Empty<TOption>();
            _searchFilter = new EditorUiList.SearchFilter<TOption>(matchesSearch);
        }

        /// <summary>
        /// Gets the title shown in the default header.
        /// </summary>
        protected abstract string Title { get; }

        /// <summary>
        /// Gets the hint shown under the title in the default header.
        /// </summary>
        protected abstract string Hint { get; }

        /// <summary>
        /// Gets the text shown when no option matches the search.
        /// </summary>
        protected abstract string EmptyMessage { get; }

        /// <summary>
        /// Gets or sets a warning shown above the search box; null hides it.
        /// </summary>
        protected string Error { get; set; }

        /// <summary>
        /// Gets the popup size.
        /// </summary>
        protected virtual Vector2 WindowSize => new Vector2(470f, 440f);

        /// <inheritdoc />
        public sealed override Vector2 GetWindowSize() => WindowSize;

        /// <inheritdoc />
        public sealed override void OnGUI(Rect rect)
        {
            Event currentEvent = Event.current;
            if (currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Escape)
            {
                editorWindow.Close();
                currentEvent.Use();
                return;
            }

            DrawHeader();
            if (Error != null)
            {
                EditorGUILayout.HelpBox(Error, MessageType.Warning);
            }

            using (EditorUiProperty.AuthoringBusyScope())
            {
                _search = EditorGUILayout.TextField(_search, EditorStyles.toolbarSearchField);
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                DrawLeadingRows();
                IReadOnlyList<int> visibleIndices = _searchFilter.GetVisibleIndices(_options, _search);
                for (int index = 0; index < visibleIndices.Count; index++)
                {
                    DrawOption(visibleIndices[index], _options[visibleIndices[index]]);
                }

                if (visibleIndices.Count == 0)
                {
                    EditorGUILayout.HelpBox(EmptyMessage, MessageType.Info);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        /// <summary>
        /// Draws the header; override to change its look.
        /// </summary>
        protected virtual void DrawHeader()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorGUILayout.LabelField(Title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(Hint, EditorStyles.miniLabel);
        }

        /// <summary>
        /// Draws rows that are always shown above the filtered options, such as a "None" row.
        /// </summary>
        protected virtual void DrawLeadingRows()
        {
        }

        /// <summary>
        /// Draws one option row.
        /// </summary>
        /// <param name="index">Index of the option in the source list.</param>
        /// <param name="option">Option to draw.</param>
        protected abstract void DrawOption(int index, TOption option);

        /// <summary>
        /// Runs <paramref name="select"/> unless authoring is busy, then closes the popup when it returns true.
        /// When it returns false the popup stays open and <see cref="Error"/> is expected to explain why.
        /// </summary>
        /// <param name="select">Applies the selection and reports whether it was accepted.</param>
        protected void SelectAndClose(Func<bool> select)
        {
            if (EditorUiProperty.IsAuthoringBusy())
            {
                return;
            }

            if (!select())
            {
                return;
            }

            editorWindow.Close();
            GUIUtility.ExitGUI();
        }
    }
}
