using System;
using System.Collections.Generic;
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
        private void DrawTranslationPreview()
        {
            EnsureTranslationRows();
            EditorGUILayout.HelpBox(
                _translationPreviewSummaryContent.text,
                _translationPreview.Issues.Count == 0 ? MessageType.Info : MessageType.Warning);
            DrawIssues(_translationPreview.Issues);
            DrawTranslationRows();
            DrawTranslationDetails();
            DrawTranslationActions();
        }

        private void DrawTranslationRows()
        {
            for (int index = 0; index < _translationRows.Count; index++)
            {
                TranslationRowSnapshot row = _translationRows[index];

                if (EditorUiList.SelectableRow(row.Primary, row.Secondary, null, index == _selectedTranslationIndex))
                {
                    _selectedTranslationIndex = index;
                }
            }
        }

        private void DrawTranslationDetails()
        {
            if (_selectedTranslationIndex < 0 || _selectedTranslationIndex >= _translationRows.Count)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Translation Details");
                EditorGUILayout.LabelField(
                    _translationRows[_selectedTranslationIndex].Value,
                    EditorStyles.wordWrappedLabel);
            }
        }

        private void DrawTranslationActions()
        {
            if (EditorGUIUtility.currentViewWidth < 320f)
            {
                DrawApplyDiscardButtons();
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawApplyDiscardButtons();
            }
        }

        private void DrawApplyDiscardButtons()
        {
            using (new EditorGUI.DisabledScope(_translationRows.Count == 0))
            {
                if (EditorUiLayout.CompactButton(
                        "Apply",
                        EditorUiMetrics.StandardActionWidth,
                        "Apply the translation preview."))
                {
                    ApplyTranslationPreview();
                }
            }

            if (EditorUiLayout.CompactButton(
                    "Discard",
                    EditorUiMetrics.StandardActionWidth,
                    "Discard the translation preview."))
            {
                ClearTranslationPreview();
            }
        }

        private void EnsureTranslationRows()
        {
            if (ReferenceEquals(_cachedTranslationPreview, _translationPreview))
            {
                return;
            }

            _cachedTranslationPreview = _translationPreview;
            _translationRows.Clear();
            _selectedTranslationIndex = -1;
            if (_translationPreview == null)
            {
                _translationPreviewSummaryContent.text = string.Empty;
                return;
            }

            _translationPreviewSummaryContent.text =
                $"Translation preview: " +
                $"{_translationPreview.Changes.Count} changes from " +
                $"{_translationPreview.SourceCharacters} source characters.";
            for (int index = 0;
                 index < _translationPreview.Changes.Count;
                 index++)
            {
                _translationRows.Add(new TranslationRowSnapshot( _translationPreview.Changes[index]));
            }

            if (_translationRows.Count > 0)
            {
                _selectedTranslationIndex = 0;
            }
        }

        private async void TranslateSelectedKeyAsync()
        {
            int generation = ++_translationGeneration;
            TranslationRequest request = CaptureTranslationRequest();
            _isTranslating = true;
            ClearTranslationPreview();
            _status = $"Translating '{request.Key}'...";
            Repaint();

            try
            {
                LocalizationTranslationPreview preview = await GoogleCloudTranslationClient.TranslateAsync(
                    request.Document.Clone(),
                    request.Source,
                    request.Targets,
                    request.ApiKey,
                    true,
                    request.Key);

                if (this == null || generation != _translationGeneration || IsStale(request))
                {
                    if (this != null && generation == _translationGeneration)
                    {
                        _status = "Translation result ignored because the source or credentials changed.";
                    }

                    return;
                }

                _translationPreview = preview;
                _translationPreviewKey = request.Key;
                _status = "Translation preview is ready.";
            }
            catch (Exception exception)
            {
                if (generation == _translationGeneration)
                {
                    _status = exception.Message;
                    Debug.LogException(exception);
                }
            }
            finally
            {
                if (generation == _translationGeneration)
                {
                    _isTranslating = false;
                    Repaint();
                }
            }
        }

        private TranslationRequest CaptureTranslationRequest()
        {
            LocalizationEditorDocument document = _document;
            string source = _translationSource;
            var targets = new List<string>();

            for (int index = 0; index < document.Locales.Count; index++)
            {
                string locale = document.Locales[index].Locale;

                if (!string.Equals(locale, source, StringComparison.OrdinalIgnoreCase))
                {
                    targets.Add(locale);
                }
            }

            return new TranslationRequest(
                _config,
                document,
                document.Revision,
                _selectedKey,
                source,
                EffectiveApiKey,
                document.FindLocale(source)?.FindEntry(_selectedKey)?.Value ?? string.Empty,
                targets);
        }

        /// <summary>Returns whether anything the request was built from changed while it was running.</summary>
        private bool IsStale(TranslationRequest request)
        {
            string currentSourceValue = _document?.FindLocale(request.Source)?.FindEntry(request.Key)?.Value
                ?? string.Empty;
            return request.Config != _config ||
                request.Document != _document ||
                request.Revision != request.Document.Revision ||
                !string.Equals(request.Key, _selectedKey, StringComparison.Ordinal) ||
                !string.Equals(request.Source, _translationSource, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(request.SourceValue, currentSourceValue, StringComparison.Ordinal) ||
                !string.Equals(request.ApiKey, EffectiveApiKey, StringComparison.Ordinal);
        }

        private readonly struct TranslationRequest
        {
            public TranslationRequest(
                LocalizationConfig config,
                LocalizationEditorDocument document,
                int revision,
                string key,
                string source,
                string apiKey,
                string sourceValue,
                List<string> targets)
            {
                Config = config;
                Document = document;
                Revision = revision;
                Key = key;
                Source = source;
                ApiKey = apiKey;
                SourceValue = sourceValue;
                Targets = targets;
            }

            public LocalizationConfig Config { get; }
            public LocalizationEditorDocument Document { get; }
            public int Revision { get; }
            public string Key { get; }
            public string Source { get; }
            public string ApiKey { get; }
            public string SourceValue { get; }
            public List<string> Targets { get; }
        }

        private void ApplyTranslationPreview()
        {
            if (_translationPreview == null)
            {
                return;
            }

            int appliedCount = 0;
            int skippedCount = 0;
            for (int index = 0;
                 index < _translationPreview.Changes.Count;
                 index++)
            {
                LocalizationTranslationChange change =
                    _translationPreview.Changes[index];
                LocalizationEditorLocale locale =
                    _document.FindLocale(change.TargetLocale);
                if (locale == null)
                {
                    skippedCount++;
                    continue;
                }
                LocalizationEditorEntry entry = locale.FindEntry(change.Key);
                if (entry == null)
                {
                    locale.Entries.Add(
                        new LocalizationEditorEntry
                        {
                            Key = change.Key,
                            Value = change.TranslatedValue
                        });
                    appliedCount++;
                }
                else if (string.IsNullOrEmpty(entry.Value))
                {
                    entry.Value = change.TranslatedValue;
                    appliedCount++;
                }
                else
                {
                    skippedCount++;
                }
            }
            ClearTranslationPreview();
            _status = skippedCount == 0
                ? $"Applied {appliedCount} translated values in memory."
                : $"Applied {appliedCount} translated values; skipped " +
                  $"{skippedCount} values that are no longer empty.";
            MarkDocumentChanged();
        }

        private void ClearTranslationPreview()
        {
            _translationPreview = null;
            _translationPreviewKey = string.Empty;
            _cachedTranslationPreview = null;
            _translationRows.Clear();
            _selectedTranslationIndex = -1;
            _translationPreviewSummaryContent.text = string.Empty;
        }

        private void GetTranslationEstimate(string key, out int stringCount, out int characterCount)
        {
            stringCount = 0;
            characterCount = 0;
            LocalizationEditorLocale source =
                _document.FindLocale(_translationSource);
            if (source == null)
            {
                return;
            }

            for (int targetIndex = 0;
                 targetIndex < _document.Locales.Count;
                 targetIndex++)
            {
                LocalizationEditorLocale target =
                    _document.Locales[targetIndex];
                if (string.Equals(target.Locale, source.Locale, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                for (int index = 0; index < source.Entries.Count; index++)
                {
                    LocalizationEditorEntry sourceEntry = source.Entries[index];
                    if ((!string.IsNullOrEmpty(key) &&
                         !string.Equals(
                             key,
                             sourceEntry.Key,
                             StringComparison.Ordinal)) ||
                        string.IsNullOrEmpty(sourceEntry.Value))
                    {
                        continue;
                    }

                    LocalizationEditorEntry targetEntry =
                        target.FindEntry(sourceEntry.Key);
                    if (targetEntry != null &&
                        !string.IsNullOrEmpty(targetEntry.Value))
                    {
                        continue;
                    }

                    stringCount++;
                    characterCount += sourceEntry.Value.Length;
                }
            }
        }

        private void CancelActiveTranslation(string reason)
        {
            if (!_isTranslating)
            {
                return;
            }

            _translationGeneration++;
            _isTranslating = false;
            _status = reason;
        }

        private void RefreshTranslationEstimate()
        {
            if (_document == null || _localeNames.Length == 0)
            {
                _translationEstimateContent.text = "0 strings · 0 chars";
                return;
            }

            GetTranslationEstimate(null, out int stringCount, out int characterCount);
            _translationEstimateContent.text =
                $"{stringCount} strings · {characterCount} chars";
        }

        private sealed class TranslationRowSnapshot
        {
            public TranslationRowSnapshot(LocalizationTranslationChange change)
            {
                Primary = new GUIContent(change.TargetLocale, change.TranslatedValue);
                Secondary = new GUIContent(change.TranslatedValue, change.TranslatedValue);
                Value = new GUIContent(change.TranslatedValue);
            }

            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public GUIContent Value { get; }
        }
    }
}
