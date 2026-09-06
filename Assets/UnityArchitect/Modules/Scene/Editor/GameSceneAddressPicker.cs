using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal sealed class GameSceneAddressPicker : PopupWindowContent
    {
        private readonly SceneCatalogEditorUtility.SceneOption[] _options;
        private readonly string _current;
        private readonly Action<string> _selected;
        private readonly EditorUiList.SearchFilter<
            SceneCatalogEditorUtility.SceneOption> _searchFilter;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _badgeContent = new GUIContent();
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
            _searchFilter =
                new EditorUiList.SearchFilter<
                    SceneCatalogEditorUtility.SceneOption>(MatchesOption);
        }

        public override Vector2 GetWindowSize() => new Vector2(470f, 440f);

        public override void OnGUI(Rect rect)
        {
            if (Event.current.type == EventType.KeyDown &&
                Event.current.keyCode == KeyCode.Escape)
            {
                editorWindow.Close();
                Event.current.Use();
                return;
            }

            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorGUILayout.LabelField(
                "Select Addressable Scene",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Search by scene, address, group, or asset path.",
                EditorStyles.miniLabel);
            using (EditorUiProperty.AuthoringBusyScope())
            {
                _search = EditorGUILayout.TextField(
                    _search,
                    EditorStyles.toolbarSearchField);
                _scroll = EditorGUILayout.BeginScrollView(_scroll);

                IReadOnlyList<int> visibleIndices =
                    _searchFilter.GetVisibleIndices(_options, _search);
                for (int index = 0; index < visibleIndices.Count; index++)
                {
                    DrawOption(_options[visibleIndices[index]]);
                }

                if (visibleIndices.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        "No Addressable scene matches this search.",
                        MessageType.Info);
                }

                EditorGUILayout.EndScrollView();
            }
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
            EditorUiProperty.UpdateContent(
                _primaryContent,
                option.Address,
                option.Path);
            EditorUiProperty.UpdateContent(
                _secondaryContent,
                option.Asset.name,
                option.Path);
            EditorUiProperty.UpdateContent(
                _badgeContent,
                option.GroupName,
                option.Path);
            if (EditorUiList.SelectableRow(
                    _primaryContent,
                    _secondaryContent,
                    _badgeContent,
                    selected))
            {
                Select(option.Address);
            }
        }

        private void Select(string value)
        {
            if (IsAuthoringBusy())
            {
                return;
            }

            _selected(value);
            editorWindow.Close();
            GUIUtility.ExitGUI();
        }

        private static bool MatchesOption(
            SceneCatalogEditorUtility.SceneOption option,
            string search) =>
            Contains(option.Address, search) ||
            Contains(option.Asset.name, search) ||
            Contains(option.GroupName, search) ||
            Contains(option.Path, search);

        private static bool IsAuthoringBusy() =>
            EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling ||
            EditorApplication.isUpdating;
    }
}
