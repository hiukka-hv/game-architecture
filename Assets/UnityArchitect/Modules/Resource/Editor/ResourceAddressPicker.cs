using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    internal sealed class ResourceAddressPicker : EditorUiSearchPopup<ResourceAddressEditorUtility.ResourceOption>
    {
        private readonly int[] _matchCounts;
        private readonly string _current;
        private readonly Func<string, bool> _selected;
        private readonly GUIContent _primaryContent = new GUIContent();
        private readonly GUIContent _secondaryContent = new GUIContent();
        private readonly GUIContent _selectedContent =
            new GUIContent("Selected");
        private readonly GUIContent _duplicateContent = new GUIContent(
            "Duplicate",
            "More than one Addressable entry owns this address.");

        public ResourceAddressPicker(
            ResourceAddressEditorUtility.ResourceOption[] options,
            string current,
            Func<string, bool> selected)
            : base(options, MatchesOption)
        {
            ResourceAddressEditorUtility.ResourceOption[] source =
                options ?? Array.Empty<ResourceAddressEditorUtility.ResourceOption>();
            _matchCounts = new int[source.Length];
            for (int index = 0; index < source.Length; index++)
            {
                _matchCounts[index] =
                    ResourceAddressEditorUtility.CountMatches(source, source[index].Address);
            }
            _current = current ?? string.Empty;
            _selected = selected ??
                        throw new ArgumentNullException(nameof(selected));
        }

        protected override string Title => "Select Addressable Resource";

        protected override string Hint => "Only entries accepted by this field are shown.";

        protected override string EmptyMessage =>
            "No compatible Addressable resource matches this search.";

        internal static bool IsOptionSelectable(int matchCount) =>
            matchCount == 1;

        protected override void DrawOption(
            int index,
            ResourceAddressEditorUtility.ResourceOption option)
        {
            int matchCount = _matchCounts[index];
            bool isSelected = string.Equals(option.Address, _current, StringComparison.Ordinal);
            EditorUiProperty.UpdateContent(_primaryContent, option.Address, option.Detail);
            EditorUiProperty.UpdateContent(_secondaryContent, option.Display, option.Detail);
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
                SelectAndClose(() => Accept(option.Address));
            }
        }

        private bool Accept(string value)
        {
            if (_selected(value))
            {
                return true;
            }

            Error = "Resource or target changed. Reopen the picker and select again.";
            return false;
        }

        private static bool MatchesOption(
            ResourceAddressEditorUtility.ResourceOption option,
            string search) => ResourceAddressEditorUtility.MatchesSearch(
                option.Address,
                option.Display,
                option.Detail,
                search);
    }
}
