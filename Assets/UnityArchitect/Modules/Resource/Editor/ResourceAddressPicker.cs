using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    internal sealed class ResourceAddressPicker : PopupWindowContent
    {
        private readonly ResourceAddressEditorUtility.ResourceOption[] _options;
        private readonly string _current;
        private readonly Action<string> _selected;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public ResourceAddressPicker(
            ResourceAddressEditorUtility.ResourceOption[] options,
            string current,
            Action<string> selected)
        {
            _options = options ??
                       Array.Empty<
                           ResourceAddressEditorUtility.ResourceOption>();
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
            EditorGUILayout.LabelField(
                "Select Addressable Resource",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Only entries accepted by this field are shown.",
                EditorStyles.miniLabel);
            _search = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            int visibleCount = 0;
            for (int index = 0; index < _options.Length; index++)
            {
                ResourceAddressEditorUtility.ResourceOption option =
                    _options[index];
                if (!ResourceAddressEditorUtility.MatchesSearch(
                        option.Address,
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
                    "No compatible Addressable resource matches this search.",
                    MessageType.Info);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawOption(
            ResourceAddressEditorUtility.ResourceOption option)
        {
            bool isSelected = string.Equals(
                option.Address,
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
                        $"{option.Display}\n{option.Address}",
                        option.Detail),
                    style))
            {
                _selected(option.Address);
                editorWindow.Close();
            }

            GUI.backgroundColor = previous;
        }
    }
}
