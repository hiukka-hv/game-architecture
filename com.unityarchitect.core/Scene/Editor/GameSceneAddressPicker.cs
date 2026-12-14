using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal sealed class GameSceneAddressPicker : EditorUiSearchPopup<SceneCatalogEditorUtility.SceneOption>
    {
        private readonly string _current;
        private readonly Action<string> _selected;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _badgeContent = new GUIContent();

        public GameSceneAddressPicker(
            SceneCatalogEditorUtility.SceneOption[] options,
            string current,
            Action<string> selected)
            : base(options, MatchesOption)
        {
            _current = current ?? string.Empty;
            _selected = selected ??
                        throw new ArgumentNullException(nameof(selected));
        }

        protected override string Title => "Select Addressable Scene";

        protected override string Hint =>
            "Search by scene, address, group, or asset path.";

        protected override string EmptyMessage =>
            "No Addressable scene matches this search.";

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

        protected override void DrawOption(
            int index,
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
                SelectAndClose(() =>
                {
                    _selected(option.Address);
                    return true;
                });
            }
        }

        private static bool Contains(string value, string search) =>
            !string.IsNullOrEmpty(value) &&
            value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        private static bool MatchesOption(
            SceneCatalogEditorUtility.SceneOption option,
            string search) =>
            Contains(option.Address, search) ||
            Contains(option.Asset.name, search) ||
            Contains(option.GroupName, search) ||
            Contains(option.Path, search);
    }
}
