using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationRoutePicker : PopupWindowContent
    {
        internal readonly struct Option
        {
            public string Value { get; }
            public string Display { get; }
            public string Detail { get; }

            public Option(string value, string display, string detail)
            {
                Value = value ?? string.Empty;
                Display = display ?? Value;
                Detail = detail ?? string.Empty;
            }
        }

        private readonly string _title;
        private readonly Option[] _options;
        private readonly string _current;
        private readonly UnityEngine.Object[] _targets;
        private readonly string _propertyPath;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public UINavigationRoutePicker(
            string title,
            Option[] options,
            string current,
            UnityEngine.Object[] targets,
            string propertyPath)
        {
            _title = title;
            _options = options ?? Array.Empty<Option>();
            _current = current ?? string.Empty;
            _targets = targets;
            _propertyPath = propertyPath;
        }

        public override Vector2 GetWindowSize() => new Vector2(470f, 440f);

        public override void OnGUI(Rect rect)
        {
            if (Event.current.type == EventType.KeyDown &&
                Event.current.keyCode == KeyCode.Escape)
            {
                editorWindow.Close();
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(_title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Search by route, target, catalog, or asset path.",
                EditorStyles.miniLabel);
            _search = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawOption(new Option(string.Empty, "None", string.Empty));

            int visibleCount = 0;
            foreach (Option option in _options)
            {
                if (!MatchesSearch(
                        option.Value,
                        option.Display,
                        option.Detail,
                        _search))
                {
                    continue;
                }

                visibleCount++;
                DrawOption(option);
            }

            if (visibleCount == 0 && !string.IsNullOrWhiteSpace(_search))
            {
                EditorGUILayout.HelpBox(
                    "No route matches this search.",
                    MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        internal static bool MatchesSearch(
            string value,
            string display,
            string detail,
            string search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            return Contains(value, search) ||
                   Contains(display, search) ||
                   Contains(detail, search);
        }

        private static bool Contains(string value, string search) =>
            !string.IsNullOrEmpty(value) &&
            value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        private void DrawOption(Option option)
        {
            bool selected = string.Equals(
                option.Value,
                _current,
                StringComparison.Ordinal);
            GUIStyle style = new GUIStyle(EditorStyles.helpBox)
            {
                alignment = TextAnchor.MiddleLeft,
                fixedHeight = 48f
            };
            Color previous = GUI.backgroundColor;
            if (selected)
            {
                GUI.backgroundColor = new Color(0.35f, 0.65f, 1f);
            }

            if (GUILayout.Button(
                    new GUIContent(
                        $"{(selected ? "✓  " : string.Empty)}{option.Display}\n" +
                        option.Detail),
                    style))
            {
                ApplySelection(option.Value);
                editorWindow.Close();
            }

            GUI.backgroundColor = previous;
        }

        private void ApplySelection(string value)
        {
            Undo.RecordObjects(_targets, "Select UI Navigation Route");
            foreach (UnityEngine.Object target in _targets)
            {
                if (target == null)
                {
                    continue;
                }

                SerializedObject serialized = new SerializedObject(target);
                SerializedProperty property =
                    serialized.FindProperty(_propertyPath);
                if (property == null ||
                    property.propertyType != SerializedPropertyType.String)
                {
                    continue;
                }

                property.stringValue = value;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }
    }
}
