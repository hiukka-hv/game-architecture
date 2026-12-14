using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    /// <summary>
    /// The shared frame of a manager window: a padded page with one label column, spaced cards, tabs and hints.
    /// </summary>
    public static class EditorUiPage
    {
        private static readonly GUILayoutOption[] TabOptions = { GUILayout.Height(EditorUiMetrics.ToolbarHeight) };

        private static readonly GUILayoutOption[] HintIconOptions =
        {
            GUILayout.Width(EditorUiMetrics.HintIconSize),
            GUILayout.Height(EditorUiMetrics.HintIconSize)
        };

        private static readonly GUIContent SharedHint = new GUIContent();
        private static int _cardDepth;

        /// <summary>True while drawing inside a card, where a section title needs no extra gap above it.</summary>
        internal static bool IsInsideCard => _cardDepth > 0;

        /// <summary>Pads the whole window and gives every labelled field the same label column until disposed.</summary>
        public static PageScope Page(float labelWidth = EditorUiMetrics.PageLabelWidth)
        {
            return new PageScope(labelWidth);
        }

        /// <summary>A boxed section with an optional title, separated from the next one by the section spacing.</summary>
        public static CardScope Card(string title = null, params GUILayoutOption[] options)
        {
            return new CardScope(title, options);
        }

        /// <summary>Full-width tabs followed by the section spacing.</summary>
        public static int Tabs(int selected, string[] labels)
        {
            int next = GUILayout.Toolbar(selected, labels, TabOptions);
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            return next;
        }

        /// <summary>Full-width tabs with tooltips, followed by the section spacing.</summary>
        public static int Tabs(int selected, GUIContent[] labels)
        {
            int next = GUILayout.Toolbar(selected, labels, TabOptions);
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            return next;
        }

        /// <summary>A quiet one-line explanation; use a HelpBox for warnings and errors.</summary>
        public static void Hint(string message)
        {
            SharedHint.text = message;
            using (new EditorGUILayout.HorizontalScope(EditorUiStyles.Hint))
            {
                GUILayout.Label(EditorGUIUtility.IconContent("console.infoicon.sml"), GUIStyle.none, HintIconOptions);
                GUILayout.Label(SharedHint, EditorUiStyles.HintText);
            }
        }

        public sealed class PageScope : IDisposable
        {
            private readonly float _previousLabelWidth;
            private readonly EditorGUILayout.VerticalScope _body;

            internal PageScope(float labelWidth)
            {
                _previousLabelWidth = EditorGUIUtility.labelWidth;
                EditorGUIUtility.labelWidth = labelWidth;
                _cardDepth = 0;
                _body = new EditorGUILayout.VerticalScope(EditorUiStyles.Page);
            }

            public void Dispose()
            {
                _body.Dispose();
                EditorGUIUtility.labelWidth = _previousLabelWidth;
            }
        }

        public sealed class CardScope : IDisposable
        {
            private readonly EditorGUILayout.VerticalScope _body;

            internal CardScope(string title, GUILayoutOption[] options)
            {
                _body = new EditorGUILayout.VerticalScope(EditorUiStyles.Card, options);
                _cardDepth++;
                if (!string.IsNullOrEmpty(title))
                {
                    EditorGUILayout.LabelField(title, EditorUiStyles.SectionTitle);
                    EditorGUILayout.Space(EditorUiMetrics.InlineSpacing);
                }
            }

            public void Dispose()
            {
                _cardDepth--;
                _body.Dispose();
            }
        }
    }
}
