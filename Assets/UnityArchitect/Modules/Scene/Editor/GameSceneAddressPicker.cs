using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal sealed class GameSceneAddressPicker : PopupWindowContent
    {
        private readonly SceneCatalogEditorUtility.SceneOption[] _options;
        private readonly string _current;
        private readonly Action<string> _selected;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public GameSceneAddressPicker(
            SceneCatalogEditorUtility.SceneOption[] options,
            string current,
            Action<string> selected)
        {
            _options = options ??
                       Array.Empty<SceneCatalogEditorUtility.SceneOption>();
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
                "Select Addressable Scene",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Search by scene, address, group, or asset path.",
                EditorStyles.miniLabel);
            _search = EditorGUILayout.TextField(
                _search,
                EditorStyles.toolbarSearchField);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            int visibleCount = 0;
            foreach (SceneCatalogEditorUtility.SceneOption option in _options)
            {
                if (!MatchesSearch(
                        option.Address,
                        option.Asset.name,
                        $"{option.GroupName} {option.Path}",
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
                    "No Addressable scene matches this search.",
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

        private void DrawOption(
            SceneCatalogEditorUtility.SceneOption option)
        {
            bool selected = string.Equals(
                option.Address,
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
                        $"{(selected ? "✓  " : string.Empty)}{option.Asset.name}\n" +
                        $"{option.Address}  ·  {option.GroupName}",
                        option.Path),
                    style))
            {
                _selected(option.Address);
                editorWindow.Close();
            }

            GUI.backgroundColor = previous;
        }
    }
}
