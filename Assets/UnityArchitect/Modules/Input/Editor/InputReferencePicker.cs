using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    internal sealed class InputReferencePicker : PopupWindowContent
    {
        private readonly string _title;
        private readonly InputReferenceEditorUtility.Option[] _options;
        private readonly string _current;
        private readonly Action<string> _selected;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public InputReferencePicker(
            string title,
            InputReferenceEditorUtility.Option[] options,
            string current,
            Action<string> selected)
        {
            _title = title;
            _options = options ??
                       Array.Empty<InputReferenceEditorUtility.Option>();
            _current = current ?? string.Empty;
            _selected = selected ??
                        throw new ArgumentNullException(nameof(selected));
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
                "Values come from imported Input Action assets.",
                EditorStyles.miniLabel);
            _search = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            int visibleCount = 0;
            for (int index = 0; index < _options.Length; index++)
            {
                InputReferenceEditorUtility.Option option = _options[index];
                if (!InputReferenceEditorUtility.MatchesSearch(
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

            if (visibleCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No input reference matches this search.",
                    MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawOption(InputReferenceEditorUtility.Option option)
        {
            bool isSelected = string.Equals(
                option.Value,
                _current,
                StringComparison.Ordinal);
            GUIStyle style = new GUIStyle(EditorStyles.helpBox)
            {
                alignment = TextAnchor.MiddleLeft,
                fixedHeight = 48f
            };
            Color previous = GUI.backgroundColor;
            if (isSelected)
            {
                GUI.backgroundColor = new Color(0.35f, 0.65f, 1f);
            }

            if (GUILayout.Button(
                    new GUIContent(
                        $"{(isSelected ? "✓  " : string.Empty)}" +
                        $"{option.Display}\n{option.Detail}"),
                    style))
            {
                _selected(option.Value);
                editorWindow.Close();
            }

            GUI.backgroundColor = previous;
        }
    }
}
