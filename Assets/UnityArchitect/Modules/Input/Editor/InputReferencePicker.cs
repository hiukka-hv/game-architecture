using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Input.Editor
{
    internal sealed class InputReferencePicker : EditorUiSearchPopup<InputReferenceEditorUtility.Option>
    {
        private readonly string _title;
        private readonly int[] _matchCounts;
        private readonly string _current;
        private readonly Func<string, bool> _selected;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _selectedContent =
            new GUIContent("Selected");
        private readonly GUIContent _duplicateContent = new GUIContent(
            "Duplicate",
            "More than one imported input entry owns this value.");

        public InputReferencePicker(
            string title,
            InputReferenceEditorUtility.Option[] options,
            string current,
            Func<string, bool> selected)
            : base(options, MatchesOption)
        {
            _title = title;
            InputReferenceEditorUtility.Option[] source =
                options ?? Array.Empty<InputReferenceEditorUtility.Option>();
            _matchCounts = new int[source.Length];
            for (int index = 0; index < source.Length; index++)
            {
                _matchCounts[index] = InputReferenceEditorUtility.CountMatches(
                    source,
                    source[index].Value);
            }
            _current = current ?? string.Empty;
            _selected = selected ??
                        throw new ArgumentNullException(nameof(selected));
        }

        protected override string Title => _title;

        protected override string Hint =>
            "Values come from the selected Input Asset Context.";

        protected override string EmptyMessage =>
            "No input reference matches this search.";

        internal static bool IsOptionSelectable(int matchCount) =>
            matchCount == 1;

        protected override void DrawOption(
            int index,
            InputReferenceEditorUtility.Option option)
        {
            int matchCount = _matchCounts[index];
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
                SelectAndClose(() => Accept(option.Value));
            }
        }

        private bool Accept(string value)
        {
            if (_selected(value))
            {
                return true;
            }

            Error = "Input source or target changed. Reopen the picker and select again.";
            return false;
        }

        private static bool MatchesOption(
            InputReferenceEditorUtility.Option option,
            string search) => InputReferenceEditorUtility.MatchesSearch(
                option.Value,
                option.Display,
                option.Detail,
                search);
    }
}
