using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.UINavigation.Tests")]

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationRoutePicker : PopupWindowContent
    {
        private static readonly Option NoneOption =
            new Option(string.Empty, "None", string.Empty, 1);

        internal readonly struct Option
        {
            public string Value { get; }
            public string Display { get; }
            public string Detail { get; }
            public int MatchCount { get; }

            public Option(
                string value,
                string display,
                string detail,
                int matchCount)
            {
                Value = value ?? string.Empty;
                Display = display ?? Value;
                Detail = detail ?? string.Empty;
                MatchCount = matchCount;
            }
        }

        private readonly EditorUiSelectionSnapshot _snapshot;
        private readonly Func<Option[]> _resolveOptions;
        private readonly Func<bool> _validateContext;
        private string _error;
        private readonly string _title;
        private readonly Option[] _options;
        private readonly string _current;
        private readonly UnityEngine.Object[] _targets;
        private readonly string _propertyPath;
        private readonly EditorUiList.SearchFilter<Option> _searchFilter;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _selectedContent =
            new GUIContent("Selected");
        private readonly GUIContent _duplicateContent = new GUIContent(
            "Duplicate",
            "More than one navigation target owns this route.");
        private string _search = string.Empty;
        private Vector2 _scroll;

        public UINavigationRoutePicker(
            string title,
            Option[] options,
            string current,
            UnityEngine.Object[] targets,
            string propertyPath,
            Func<Option[]> resolveOptions,
            Func<bool> validateContext = null)
        {
            _snapshot = new EditorUiSelectionSnapshot(targets);
            _validateContext = validateContext;
            _resolveOptions = resolveOptions ?? throw new ArgumentNullException(nameof(resolveOptions));
            _title = title;
            _options = options ?? Array.Empty<Option>();
            _current = current ?? string.Empty;
            _targets = targets;
            _propertyPath = propertyPath;
            _searchFilter =
                new EditorUiList.SearchFilter<Option>(MatchesOption);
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
                "Search by route, target, catalog, or asset path.",
                EditorStyles.miniLabel);
            if (!string.IsNullOrEmpty(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Warning);
            }
            using (EditorUiProperty.AuthoringBusyScope())
            {
                _search = EditorGUILayout.TextField(
                    _search,
                    EditorStyles.toolbarSearchField);
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                DrawOption(NoneOption);

                IReadOnlyList<int> visibleIndices =
                    _searchFilter.GetVisibleIndices(_options, _search);
                for (int index = 0; index < visibleIndices.Count; index++)
                {
                    DrawOption(_options[visibleIndices[index]]);
                }

                if (visibleIndices.Count == 0 &&
                    !string.IsNullOrWhiteSpace(_search))
                {
                    EditorGUILayout.HelpBox(
                        "No route matches this search.",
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

        internal static bool IsOptionSelectable(int matchCount) =>
            matchCount == 1;

        private void DrawOption(Option option)
        {
            bool selected = string.Equals(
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
                    option.MatchCount > 1
                        ? _duplicateContent
                        : selected
                            ? _selectedContent
                            : null,
                    selected,
                    IsOptionSelectable(option.MatchCount)))
            {
                Select(option.Value);
            }
        }

        private void Select(string value)
        {
            if (!TryApply(value))
            {
                _error = "Route or target changed. Reopen the picker and select a current route.";
                return;
            }

            editorWindow.Close();
            GUIUtility.ExitGUI();
        }

        internal bool TryApply(string value)
        {
            if (!_snapshot.IsCurrent() ||
                (_validateContext != null && !_validateContext()))
            {
                return false;
            }

            bool valid = string.IsNullOrEmpty(value);
            foreach (Option option in _resolveOptions())
            {
                if (option.Value == value && option.MatchCount == 1)
                {
                    valid = true;
                }
            }

            if (!valid)
            {
                return false;
            }

            EditorUiProperty.ApplyStringToTargets(_targets, _propertyPath, value, "Select UI Navigation Route");
            return true;
        }

        private static bool MatchesOption(Option option, string search) =>
            MatchesSearch(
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
