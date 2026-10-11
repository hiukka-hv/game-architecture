using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    internal sealed class ResourceAddressPicker : PopupWindowContent
    {
        private readonly ResourceAddressEditorUtility.ResourceOption[] _options;
        private readonly int[] _matchCounts;
        private readonly string _current;
        private readonly Func<string, bool> _selected;
        private readonly EditorUiList.SearchFilter<
            ResourceAddressEditorUtility.ResourceOption> _searchFilter;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _selectedContent =
            new GUIContent("Selected");
        private readonly GUIContent _duplicateContent = new GUIContent(
            "Duplicate",
            "More than one Addressable entry owns this address.");
        private string _error;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public ResourceAddressPicker(
            ResourceAddressEditorUtility.ResourceOption[] options,
            string current,
            Func<string, bool> selected)
        {
            _options = options ??
                       Array.Empty<
                           ResourceAddressEditorUtility.ResourceOption>();
            _matchCounts = new int[_options.Length];
            for (int index = 0; index < _options.Length; index++)
            {
                _matchCounts[index] =
                    ResourceAddressEditorUtility.CountMatches(
                        _options,
                        _options[index].Address);
            }
            _current = current ?? string.Empty;
            _selected = selected ??
                        throw new ArgumentNullException(nameof(selected));
            _searchFilter =
                new EditorUiList.SearchFilter<
                    ResourceAddressEditorUtility.ResourceOption>(MatchesOption);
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
                "Select Addressable Resource",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Only entries accepted by this field are shown.",
                EditorStyles.miniLabel);
            if (_error != null)
            {
                EditorGUILayout.HelpBox(_error, MessageType.Warning);
            }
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
                    DrawOption(visibleIndices[index]);
                }

                if (visibleIndices.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        "No compatible Addressable resource matches this " +
                        "search.",
                        MessageType.Info);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        internal static bool IsOptionSelectable(int matchCount) =>
            matchCount == 1;

        private void DrawOption(int optionIndex)
        {
            ResourceAddressEditorUtility.ResourceOption option =
                _options[optionIndex];
            int matchCount = _matchCounts[optionIndex];
            bool isSelected = string.Equals(
                option.Address,
                _current,
                StringComparison.Ordinal);
            EditorUiProperty.UpdateContent(
                _primaryContent,
                option.Address,
                option.Detail);
            EditorUiProperty.UpdateContent(
                _secondaryContent,
                option.Display,
                option.Detail);
            if (EditorUiList.SelectableRow(
                    _primaryContent,
                    _secondaryContent,
                    matchCount > 1
                        ? _duplicateContent
                        : isSelected
                            ? _selectedContent
                            : null,
                    isSelected,
                    IsOptionSelectable(matchCount)))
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

            if (!_selected(value))
            {
                _error = "Resource or target changed. Reopen the picker and select again.";
                return;
            }
            editorWindow.Close();
            GUIUtility.ExitGUI();
        }

        private static bool MatchesOption(
            ResourceAddressEditorUtility.ResourceOption option,
            string search) => ResourceAddressEditorUtility.MatchesSearch(
                option.Address,
                option.Display,
                option.Detail,
                search);

        private static bool IsAuthoringBusy() =>
            EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling ||
            EditorApplication.isUpdating;
    }
}
