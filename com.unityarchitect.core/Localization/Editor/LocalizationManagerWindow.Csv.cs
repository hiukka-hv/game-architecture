using System.IO;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    public sealed partial class LocalizationManagerWindow : EditorWindow
    {
        private void DrawCsvPreview()
        {
            if (_csvPreview == null)
            {
                return;
            }

            if (_csvPreview.Changes.Count == 0)
            {
                DrawIssues(_csvPreview.Issues);
                if (_csvPreview.Issues.Count == 0)
                {
                    EditorGUILayout.HelpBox("CSV matches current localization data.", MessageType.Info);
                }
                if (EditorUiLayout.CompactButton("Discard Preview", 112f))
                {
                    _csvPreview = null;
                    ResetCsvSelectionCache();
                }
                return;
            }

            EnsureCsvSelectionCache();
            EditorGUILayout.HelpBox(
                _csvSelectionSummaryContent.text,
                _cachedCsvSelectionValid
                    ? MessageType.Info
                    : MessageType.Error);
            DrawIssues(_cachedCsvSelectionIssues);

            DrawCsvChanges();

            if (EditorGUIUtility.currentViewWidth < 480f)
            {
                DrawSelectAllCsvAction(true);
                DrawApplyCsvAction(true);
                DrawDiscardCsvAction(true);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawSelectAllCsvAction(false);
                    DrawApplyCsvAction(false);
                    DrawDiscardCsvAction(false);
                }
            }
        }

        private void DrawSelectAllCsvAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(_cachedCsvExcludedCount == 0))
            {
                bool clicked = expand
                    ? GUILayout.Button(SelectAllCsvActionContent, FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(SelectAllCsvActionContent, EditorUiMetrics.StandardActionWidth);
                if (clicked)
                {
                    _csvPreview.ResetExclusions();
                    InvalidateCsvSelectionCache();
                }
            }
        }

        private void DrawApplyCsvAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(!_cachedCsvSelectionValid || _cachedCsvIncludedCount == 0))
            {
                bool clicked = expand
                    ? GUILayout.Button(ApplyCsvActionContent, FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(ApplyCsvActionContent, EditorUiMetrics.StandardActionWidth);
                if (clicked)
                {
                    _document = _cachedCsvSelectedDocument;
                    _csvPreview = null;
                    ResetCsvSelectionCache();
                    MarkDocumentChanged(true);
                    _status =
                        "All selected CSV changes applied in memory.";
                }
            }
        }

        private void DrawDiscardCsvAction(bool expand)
        {
            bool clicked = expand
                ? GUILayout.Button(DiscardCsvActionContent, FullWidthActionOptions)
                : EditorUiLayout.CompactButton(DiscardCsvActionContent, EditorUiMetrics.StandardActionWidth);
            if (clicked)
            {
                _csvPreview = null;
                ResetCsvSelectionCache();
            }
        }

        private void EnsureCsvSelectionCache()
        {
            if (_csvPreview == null || _document == null)
            {
                ResetCsvSelectionCache();
                return;
            }

            if (_cachedCsvPreview == _csvPreview &&
                _cachedCsvSourceDocument == _document &&
                _cachedCsvDocumentRevision == _document.Revision &&
                _cachedCsvSelectionGeneration == _csvSelectionGeneration)
            {
                return;
            }

            _cachedCsvSelectionValid =
                _csvPreview.TryBuildSelectedDocument(
                    _document,
                    out _cachedCsvSelectedDocument,
                    out _cachedCsvSelectionIssues);
            _cachedCsvAddedValues = _csvPreview.GetCount(LocalizationCsvChangeKind.Add);
            _cachedCsvUpdatedValues = _csvPreview.GetCount(LocalizationCsvChangeKind.Update);
            _cachedCsvIncludedCount = _csvPreview.IncludedCount;
            _cachedCsvExcludedCount = _csvPreview.ExcludedCount;
            int addedLocaleCount = _csvPreview.GetAddedLocaleCount();
            int addedKeyCount = _csvPreview.GetAddedKeyCount();
            _csvSelectionSummaryContent.text =
                $"Selected: {addedLocaleCount} locales, " +
                $"{addedKeyCount} keys, " +
                $"{_cachedCsvAddedValues} values added, " +
                $"{_cachedCsvUpdatedValues} values updated. " +
                $"Excluded: {_cachedCsvExcludedCount}.";
            _cachedCsvPreview = _csvPreview;
            _cachedCsvSourceDocument = _document;
            _cachedCsvDocumentRevision = _document.Revision;
            _cachedCsvSelectionGeneration = _csvSelectionGeneration;
            RebuildCsvChangeRows();
        }

        private void InvalidateCsvSelectionCache()
        {
            _csvSelectionGeneration++;
            _cachedCsvSelectionGeneration = -1;
        }

        private void ResetCsvSelectionCache()
        {
            _cachedCsvPreview = null;
            _cachedCsvSourceDocument = null;
            _cachedCsvSelectedDocument = null;
            _cachedCsvSelectionIssues.Clear();
            _cachedCsvDocumentRevision = -1;
            _cachedCsvSelectionGeneration = -1;
            _cachedCsvAddedValues = 0;
            _cachedCsvUpdatedValues = 0;
            _cachedCsvIncludedCount = 0;
            _cachedCsvExcludedCount = 0;
            _cachedCsvSelectionValid = false;
            _csvSelectionSummaryContent.text = string.Empty;
            _csvChangeRows.Clear();
            _selectedCsvChange = null;
        }

        private void DrawCsvChanges()
        {
            if (_csvChangeRows.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space(5f);
            EditorUiLayout.DrawSectionHeader("Selected Changes");

            for (int index = 0; index < _csvChangeRows.Count; index++)
            {
                CsvChangeRowSnapshot row = _csvChangeRows[index];
                if (EditorUiList.SelectableRow(row.Primary, row.Secondary, row.Badge, row.Change == _selectedCsvChange))
                {
                    _selectedCsvChange = row.Change;
                }
            }

            CsvChangeRowSnapshot selected = FindSelectedCsvChangeRow();
            if (selected == null)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Change Details");
                if (!string.IsNullOrEmpty(selected.Before.text))
                {
                    EditorGUILayout.LabelField(selected.Before, EditorStyles.wordWrappedMiniLabel);
                }
                EditorGUILayout.LabelField(selected.After, EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (EditorUiLayout.CompactButton(ExcludeCsvChangeContent, 44f))
                    {
                        selected.Change.Included = false;
                        InvalidateCsvSelectionCache();
                        _status =
                            $"Excluded CSV change " +
                            $"'{selected.Change.Locale}:" +
                            $"{selected.Change.Key}'.";
                    }
                }
            }
        }

        private void RebuildCsvChangeRows()
        {
            LocalizationCsvChange previousSelection = _selectedCsvChange;
            _csvChangeRows.Clear();
            for (int index = 0;
                 index < _csvPreview.Changes.Count;
                 index++)
            {
                LocalizationCsvChange change = _csvPreview.Changes[index];
                if (change.Included)
                {
                    _csvChangeRows.Add(new CsvChangeRowSnapshot(change));
                }
            }

            _selectedCsvChange = previousSelection != null &&
                                 previousSelection.Included
                ? previousSelection
                : _csvChangeRows.Count > 0
                    ? _csvChangeRows[0].Change
                    : null;
        }

        private CsvChangeRowSnapshot FindSelectedCsvChangeRow()
        {
            for (int index = 0; index < _csvChangeRows.Count; index++)
            {
                if (_csvChangeRows[index].Change == _selectedCsvChange)
                {
                    return _csvChangeRows[index];
                }
            }

            return null;
        }

        private void ExportCsv()
        {
            string path = EditorUtility.SaveFilePanel(
                "Export Localization CSV",
                Application.dataPath,
                "localization.csv",
                "csv");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Execute(
                () =>
                {
                    LocalizationCsvUtility.Export(path, _document);
                    _status = $"CSV exported to {path}";
                },
                false);
        }

        private void PreviewCsvImport()
        {
            string path = EditorUtility.OpenFilePanel("Import Localization CSV", Application.dataPath, "csv");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Execute(
                () =>
                {
                    _csvPreview = LocalizationCsvUtility.CreateImportPreview(path, _document, _csvPolicy);
                    InvalidateCsvSelectionCache();
                    _status = "CSV import preview is ready.";
                },
                false);
        }

        private sealed class CsvChangeRowSnapshot
        {
            public CsvChangeRowSnapshot(LocalizationCsvChange change)
            {
                Change = change;
                string tooltip =
                    $"{change.Locale}:{change.Key}";
                Primary = new GUIContent(change.Key, tooltip);
                Secondary = new GUIContent(change.Locale, tooltip);
                Badge = new GUIContent(change.Kind == LocalizationCsvChangeKind.Update ? "Update" : "New", tooltip);
                Before = new GUIContent(
                    change.Kind == LocalizationCsvChangeKind.Update
                        ? "Before: " + (change.PreviousValue ?? string.Empty)
                        : string.Empty);
                After = new GUIContent(
                    (change.Kind == LocalizationCsvChangeKind.Update
                        ? "After: "
                        : "Value: ") +
                    (change.Value ?? string.Empty));
            }

            public LocalizationCsvChange Change { get; }
            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public GUIContent Badge { get; }
            public GUIContent Before { get; }
            public GUIContent After { get; }
        }
    }
}
