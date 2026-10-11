using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    internal sealed class InputReferencePicker : PopupWindowContent
    {
        private readonly string _title;
        private readonly InputReferenceEditorUtility.Option[] _options;
        private readonly int[] _matchCounts;
        private readonly string _current;
        private readonly Func<string, bool> _selected;
        private readonly EditorUiList.SearchFilter<
            InputReferenceEditorUtility.Option> _searchFilter;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _selectedContent =
            new GUIContent("Selected");
        private readonly GUIContent _duplicateContent = new GUIContent(
            "Duplicate",
            "More than one imported input entry owns this value.");
        private string _error;
        private string _search = string.Empty;
        private Vector2 _scroll;

        public InputReferencePicker(
            string title,
            InputReferenceEditorUtility.Option[] options,
            string current,
            Func<string, bool> selected)
        {
            _title = title;
            _options = options ??
                       Array.Empty<InputReferenceEditorUtility.Option>();
            _matchCounts = new int[_options.Length];
            for (int index = 0; index < _options.Length; index++)
            {
                _matchCounts[index] = InputReferenceEditorUtility.CountMatches(
                    _options,
                    _options[index].Value);
            }
            _current = current ?? string.Empty;
            _selected = selected ??
                        throw new ArgumentNullException(nameof(selected));
            _searchFilter =
                new EditorUiList.SearchFilter<
                    InputReferenceEditorUtility.Option>(MatchesOption);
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
            EditorGUILayout.LabelField(_title, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Values come from the selected Input Asset Context.",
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
                        "No input reference matches this search.",
                        MessageType.Info);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        internal static bool IsOptionSelectable(int matchCount) =>
            matchCount == 1;

        private void DrawOption(int optionIndex)
        {
            InputReferenceEditorUtility.Option option = _options[optionIndex];
            int matchCount = _matchCounts[optionIndex];
            bool isSelected = string.Equals(
                option.Value,
                _current,
                StringComparison.Ordinal);
            EditorUiProperty.UpdateContent(
                _primaryContent,
                option.Display,
                option.Detail);
            EditorUiProperty.UpdateContent(
                _secondaryContent,
                option.Detail,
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
                Select(option.Value);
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
                _error = "Input source or target changed. Reopen the picker and select again.";
                return;
            }
            editorWindow.Close();
            GUIUtility.ExitGUI();
        }

        private static bool MatchesOption(
            InputReferenceEditorUtility.Option option,
            string search) => InputReferenceEditorUtility.MatchesSearch(
                option.Value,
                option.Display,
                option.Detail,
                search);

        private static bool IsAuthoringBusy() =>
            EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling ||
            EditorApplication.isUpdating;
    }
}
