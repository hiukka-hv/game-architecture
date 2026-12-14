using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public sealed partial class PrivacyPurposeReferenceDrawer : PropertyDrawer
    {
        private sealed class PurposePicker : EditorUiSearchPopup<OptionRow>
        {
            private static readonly GUIContent NoneContent = new GUIContent(
                "None",
                "Clear the optional privacy purpose reference.");

            private readonly string _current;
            private readonly Action<string> _onSelected;

            public PurposePicker(OptionSnapshot snapshot, string current, Action<string> onSelected)
                : base(
                    (snapshot ?? throw new ArgumentNullException(nameof(snapshot))).Rows,
                    Matches)
            {
                _current = current ?? string.Empty;
                _onSelected = onSelected ??
                    throw new ArgumentNullException(nameof(onSelected));
            }

            protected override string Title => "Privacy Purpose";

            protected override string Hint => "Choose a stable purpose ID.";

            protected override string EmptyMessage => "No privacy purpose matches this search.";

            protected override Vector2 WindowSize => new Vector2(410f, 430f);

            protected override void DrawHeader()
            {
                EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
                EditorUiLayout.DrawSectionHeader(Title, Hint);
            }

            protected override void DrawLeadingRows()
            {
                if (EditorUiList.SelectableRow(NoneContent, null, null, _current.Length == 0))
                {
                    Select(string.Empty);
                }
            }

            protected override void DrawOption(int index, OptionRow row)
            {
                if (EditorUiList.SelectableRow(
                        row.Primary,
                        row.Secondary,
                        row.Badge,
                        string.Equals(_current, row.Id, StringComparison.Ordinal),
                        row.IsSelectable))
                {
                    Select(row.Id);
                }
            }

            private static bool Matches(OptionRow row, string search)
            {
                return row != null &&
                       (row.Primary.text.IndexOf(
                            search,
                            StringComparison.OrdinalIgnoreCase) >= 0 ||
                        row.Secondary.text.IndexOf(
                            search,
                            StringComparison.OrdinalIgnoreCase) >= 0);
            }

            private void Select(string value)
            {
                SelectAndClose(() =>
                {
                    _onSelected(value);
                    return true;
                });
            }
        }

        private static void ApplySelection(UnityEngine.Object[] targets, string propertyPath, string selected)
        {
            EditorUiProperty.ApplyStringToTargets(targets, propertyPath, selected, "Select Privacy Purpose");
        }

        private string GetIssueMessage(PrivacyConsentCatalog catalog, string value, bool ambiguous)
        {
            string catalogName = catalog == null ? string.Empty : catalog.name;
            if (string.Equals(_issueValue, value, StringComparison.Ordinal) &&
                string.Equals(
                    _issueCatalogName,
                    catalogName,
                    StringComparison.Ordinal) &&
                _issueWasAmbiguous == ambiguous)
            {
                return _issueMessage;
            }

            _issueValue = value;
            _issueCatalogName = catalogName;
            _issueWasAmbiguous = ambiguous;
            _issueMessage = ambiguous
                ? $"Purpose '{value}' occurs more than once in catalog " +
                  $"'{catalogName}' and is ambiguous."
                : $"Purpose '{value}' is not in catalog '{catalogName}'.";
            return _issueMessage;
        }
    }
}
