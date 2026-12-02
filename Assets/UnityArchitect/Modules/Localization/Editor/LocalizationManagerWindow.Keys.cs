using System;
using System.Collections.Generic;
using System.Globalization;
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
        private void DrawTranslationsTab()
        {
            if (EditorGUIUtility.currentViewWidth < TranslationWideThreshold)
            {
                DrawKeyList(false);
                GUILayout.Space(6f);
                DrawSelectedKey();
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawKeyList(true);
                GUILayout.Space(6f);
                DrawSelectedKey();
            }
        }

        private void DrawKeyList(bool fixedWidth)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       fixedWidth
                           ? FixedKeyListOptions
                           : FlexibleKeyListOptions))
            {
                EditorUiLayout.DrawSectionHeader("Keys");
                _filter = EditorGUILayout.TextField(GUIContent.none, _filter, EditorStyles.toolbarSearchField);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _newKey = EditorGUILayout.TextField(_newKey);
                    if (EditorUiLayout.CompactButton("Add", 48f))
                    {
                        AddKey();
                    }
                }

                _keyListScroll = EditorGUILayout.BeginScrollView(_keyListScroll);
                IReadOnlyList<int> visible =
                    _keySearchFilter.GetVisibleIndices(_keyRows, _filter, _keyRowsVersion);
                for (int visibleIndex = 0;
                     visibleIndex < visible.Count;
                     visibleIndex++)
                {
                    KeyListSnapshot row = _keyRows[visible[visibleIndex]];
                    bool selected = string.Equals(row.Key, _selectedKey, StringComparison.Ordinal);
                    if (EditorUiList.SelectableRow(row.Primary, row.Secondary, null, selected))
                    {
                        SelectKey(row.Key);
                    }
                }

                if (visible.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        _keyRows.Count == 0
                            ? "Add a localization key to begin."
                            : "No localization key matches this search.",
                        MessageType.Info);
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedKey()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, SelectedKeyOptions))
            {
                if (string.IsNullOrEmpty(_selectedKey) ||
                    !_document.ContainsKey(_selectedKey))
                {
                    EditorGUILayout.HelpBox("Select a key or add a new one.", MessageType.Info);
                    return;
                }

                EditorUiLayout.DrawSectionHeader("Selected Key");
                bool stacked = EditorGUIUtility.currentViewWidth < 420f;
                if (stacked)
                {
                    DrawSelectedKeyField();

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawSelectedKeyActions(true);
                    }
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawSelectedKeyField();
                        DrawSelectedKeyActions(false);
                    }
                }

                _keyDetailScroll = EditorGUILayout.BeginScrollView(_keyDetailScroll);
                for (int index = 0; index < _localeValueRows.Count; index++)
                {
                    DrawLocaleValue(_localeValueRows[index]);
                }

                EditorGUILayout.Space(6f);
                DrawKeyTranslation();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedKeyField()
        {
            if (!_isRenamingSelectedKey)
            {
                Rect position = EditorGUILayout.GetControlRect();
                Rect valuePosition = EditorGUI.PrefixLabel(position, SelectedKeyLabelContent);
                EditorGUI.SelectableLabel(valuePosition, _selectedKey, EditorStyles.textField);
                return;
            }

            _renamedKey = EditorUiLayout.DrawFocusedTextField(
                SelectedKeyLabelContent,
                _renamedKey,
                SelectedKeyRenameControlName);
            if (_focusRenamedKeyField &&
                Event.current.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(SelectedKeyRenameControlName);
                _focusRenamedKeyField = false;
                Repaint();
            }
        }

        private void DrawSelectedKeyActions(bool expand)
        {
            if (_isRenamingSelectedKey)
            {
                if (DrawSelectedKeyAction("Save", expand))
                {
                    RenameSelectedKey();
                }

                if (DrawSelectedKeyAction("Cancel", expand))
                {
                    CancelSelectedKeyRename();
                }
                return;
            }

            if (DrawSelectedKeyAction("Rename", expand))
            {
                BeginSelectedKeyRename();
            }

            if (DrawSelectedKeyAction("Remove", expand))
            {
                RemoveSelectedKey();
                GUIUtility.ExitGUI();
            }
        }

        private static bool DrawSelectedKeyAction(string label, bool expand)
        {
            return expand
                ? GUILayout.Button(label, FullWidthActionOptions)
                : EditorUiLayout.CompactButton(label, 68f);
        }

        private void BeginSelectedKeyRename()
        {
            _isRenamingSelectedKey = true;
            _renamedKey = _selectedKey;
            FocusSelectedKeyRename();
        }

        private void CancelSelectedKeyRename()
        {
            ResetSelectedKeyRename();
            GUI.FocusControl(null);
            Repaint();
        }

        private void ResetSelectedKeyRename()
        {
            _isRenamingSelectedKey = false;
            _focusRenamedKeyField = false;
            _renamedKey = _selectedKey;
        }

        private void FocusSelectedKeyRename()
        {
            _focusRenamedKeyField = true;
            Repaint();
        }

        private void DrawLocaleValue(LocaleValueSnapshot row)
        {
            LocalizationEditorLocale locale = row.Locale;
            LocalizationEditorEntry entry = row.Entry;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(row.Label, EditorStyles.boldLabel, LocaleLabelOptions);

                string currentValue = entry?.Value ?? string.Empty;
                float fieldHeight = currentValue.IndexOf('\n') >= 0
                    ? 36f
                    : EditorGUIUtility.singleLineHeight + 2f;
                EditorGUI.BeginChangeCheck();
                string nextValue = EditorUiLayout.DrawFocusedTextArea(
                    GUIContent.none,
                    currentValue,
                    row.ControlName,
                    fieldHeight);
                if (EditorGUI.EndChangeCheck())
                {
                    if (entry == null)
                    {
                        if (!string.IsNullOrEmpty(nextValue))
                        {
                            entry = new LocalizationEditorEntry
                            {
                                Key = _selectedKey,
                                Value = nextValue
                            };
                            locale.Entries.Add(entry);
                            row.Entry = entry;
                        }
                    }
                    else if (!row.IsFallback &&
                             string.IsNullOrEmpty(nextValue))
                    {
                        locale.Entries.Remove(entry);
                        row.Entry = null;
                    }
                    else
                    {
                        entry.Value = nextValue;
                    }

                    ScheduleDocumentRefresh();
                }

            }
        }

        private string BuildLocaleValueTooltip(string locale, bool isMissing, string fallbackValue)
        {
            List<string> roles = new List<string>();
            if (string.Equals(locale, _translationSource, StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("translation source");
            }
            if (string.Equals(locale, _document.DefaultLocale, StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("default");
            }
            if (string.Equals(locale, _document.FallbackLocale, StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("fallback");
            }

            string tooltip = GetLocaleDisplayName(locale);
            if (roles.Count > 0)
            {
                tooltip += " · " + string.Join(", ", roles);
            }
            if (isMissing)
            {
                tooltip += "\nMissing value; runtime fallback: " +
                           fallbackValue;
            }
            return tooltip;
        }

        private void DrawKeyTranslation()
        {
            LocalizationEditorLocale source =
                _document.FindLocale(_translationSource);
            LocalizationEditorEntry sourceEntry =
                source?.FindEntry(_selectedKey);
            int targetCount = Math.Max(0, _document.Locales.Count - 1);
            bool unavailable = string.IsNullOrEmpty(EffectiveApiKey) ||
                               sourceEntry == null ||
                               string.IsNullOrEmpty(sourceEntry.Value) ||
                               targetCount == 0;

            using (new EditorGUI.DisabledScope(unavailable || _isTranslating))
            {
                if (EditorUiLayout.PrimaryButton(_isTranslating ? "Translating..." : "Translate All Languages"))
                {
                    TranslateSelectedKeyAsync();
                }
            }

            if (string.IsNullOrEmpty(EffectiveApiKey))
            {
                EditorGUILayout.HelpBox("Configure a Google Cloud API key in Tools.", MessageType.Info);
            }
            else if (sourceEntry == null ||
                     string.IsNullOrEmpty(sourceEntry.Value))
            {
                EditorGUILayout.HelpBox(
                    $"Enter a value for source language '{_translationSource}'.",
                    MessageType.Info);
            }

            if (_translationPreview == null ||
                !string.Equals(
                    _translationPreviewKey,
                    _selectedKey,
                    StringComparison.Ordinal))
            {
                return;
            }

            DrawTranslationPreview();
        }

        private void AddKey()
        {
            Execute(
                () =>
                {
                    string key = _newKey?.Trim();
                    if (string.IsNullOrEmpty(key))
                    {
                        throw new InvalidOperationException("Localization key cannot be empty.");
                    }
                    if (_document.ContainsKey(key))
                    {
                        throw new InvalidOperationException(
                            $"Key '{key}' already exists.");
                    }

                    LocalizationEditorLocale fallback =
                        _document.FindLocale(_document.FallbackLocale);
                    fallback.Entries.Add(
                        new LocalizationEditorEntry
                        {
                            Key = key,
                            Value = string.Empty
                        });
                    _newKey = string.Empty;
                    SelectKey(key);
                    _status = $"Key '{key}' added to the fallback locale.";
                });
        }

        private void SelectKey(string key)
        {
            string nextKey = key ?? string.Empty;
            bool selectionChanged = !string.Equals(_selectedKey, nextKey, StringComparison.Ordinal);
            if (selectionChanged)
            {
                ResetSelectedKeyRename();
                CancelActiveTranslation("Selected localization key changed.");
            }

            _selectedKey = nextKey;
            if (!_isRenamingSelectedKey)
            {
                _renamedKey = _selectedKey;
            }
            _keyDetailScroll = Vector2.zero;
            RebuildLocaleValueRows();
            if (!string.Equals(_translationPreviewKey, _selectedKey, StringComparison.Ordinal))
            {
                ClearTranslationPreview();
            }
        }

        private void RenameSelectedKey()
        {
            string requested = _renamedKey?.Trim();
            if (string.IsNullOrEmpty(requested))
            {
                _status = "Localization key cannot be empty.";
                FocusSelectedKeyRename();
                return;
            }

            if (string.Equals(requested, _selectedKey, StringComparison.Ordinal))
            {
                CancelSelectedKeyRename();
                _status = "Localization key was not changed.";
                return;
            }

            if (_document.ContainsKey(requested))
            {
                _status = $"Key '{requested}' already exists.";
                FocusSelectedKeyRename();
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "Rename Localization Key",
                    "Serialized Inspector fields store the selected key " +
                    "value and are not rewritten automatically. Rename " +
                    $"'{_selectedKey}' to '{requested}' anyway? Invalid " +
                    "references will be highlighted in their Inspectors.",
                    "Rename",
                    "Cancel"))
            {
                FocusSelectedKeyRename();
                return;
            }

            Execute(
                () =>
                {
                    string next = requested;
                    if (string.IsNullOrEmpty(next))
                    {
                        throw new InvalidOperationException("Localization key cannot be empty.");
                    }
                    if (_document.ContainsKey(next) &&
                        !string.Equals(
                            next,
                            _selectedKey,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Key '{next}' already exists.");
                    }

                    string previous = _selectedKey;
                    for (int localeIndex = 0;
                         localeIndex < _document.Locales.Count;
                         localeIndex++)
                    {
                        LocalizationEditorEntry entry =
                            _document.Locales[localeIndex]
                                .FindEntry(previous);
                        if (entry != null)
                        {
                            entry.Key = next;
                        }
                    }
                    SelectKey(next);
                    _status = $"Key '{previous}' renamed to '{next}'.";
                });
        }

        private void RemoveSelectedKey()
        {
            if (!EditorUtility.DisplayDialog(
                    "Remove Localization Key",
                    $"Remove '{_selectedKey}' from every language? " +
                    "Serialized Inspector references are not removed and " +
                    "will be highlighted as missing.",
                    "Remove",
                    "Cancel"))
            {
                return;
            }

            string removed = _selectedKey;
            for (int localeIndex = 0;
                 localeIndex < _document.Locales.Count;
                 localeIndex++)
            {
                LocalizationEditorLocale locale =
                    _document.Locales[localeIndex];
                LocalizationEditorEntry entry = locale.FindEntry(removed);
                if (entry != null)
                {
                    locale.Entries.Remove(entry);
                }
            }
            SelectKey(string.Empty);
            _status = $"Key '{removed}' removed from every language.";
            MarkDocumentChanged();
        }

        private void RebuildKeyRows()
        {
            _keyRows.Clear();
            if (_document != null)
            {
                List<string> keys = _document.GetAllKeys();
                LocalizationEditorLocale fallback =
                    _document.FindLocale(_document.FallbackLocale);
                for (int index = 0; index < keys.Count; index++)
                {
                    string key = keys[index];
                    string fallbackValue =
                        fallback?.FindEntry(key)?.Value ?? string.Empty;
                    string searchText = key;
                    for (int localeIndex = 0;
                         localeIndex < _document.Locales.Count;
                         localeIndex++)
                    {
                        string value = _document.Locales[localeIndex]
                            .FindEntry(key)?.Value;
                        if (!string.IsNullOrEmpty(value))
                        {
                            searchText += "\n" + value;
                        }
                    }

                    _keyRows.Add(new KeyListSnapshot( key, fallbackValue, searchText));
                }
            }

            _keyRowsVersion++;
            _keySearchFilter.Invalidate();
            RebuildLocaleValueRows();
            RefreshTranslationEstimate();
        }

        private void RebuildLocaleValueRows()
        {
            _localeValueRows.Clear();
            if (_document == null || string.IsNullOrEmpty(_selectedKey))
            {
                return;
            }

            LocalizationEditorLocale fallback =
                _document.FindLocale(_document.FallbackLocale);
            string fallbackValue =
                fallback?.FindEntry(_selectedKey)?.Value ?? string.Empty;
            for (int index = 0; index < _document.Locales.Count; index++)
            {
                LocalizationEditorLocale locale = _document.Locales[index];
                LocalizationEditorEntry entry = locale.FindEntry(_selectedKey);
                bool isFallback = string.Equals(
                    locale.Locale,
                    _document.FallbackLocale,
                    StringComparison.OrdinalIgnoreCase);
                string controlName =
                    LocaleValueControlPrefix +
                    index.ToString(CultureInfo.InvariantCulture) + "." +
                    _selectedKey + "." + locale.Locale;
                _localeValueRows.Add(
                    new LocaleValueSnapshot(
                        locale,
                        entry,
                        isFallback,
                        new GUIContent(
                            locale.Locale,
                            BuildLocaleValueTooltip(
                                locale.Locale,
                                entry == null,
                                fallbackValue)),
                        controlName));
            }
        }

        private static bool MatchesKeySearch(KeyListSnapshot row, string query)
        {
            return row.SearchText.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class KeyListSnapshot
        {
            public KeyListSnapshot(string key, string fallback, string searchText)
            {
                Key = key;
                SearchText = searchText ?? string.Empty;
                Primary = new GUIContent(key, fallback);
                Secondary = new GUIContent(string.IsNullOrEmpty(fallback) ? "No fallback text" : fallback, fallback);
            }

            public string Key { get; }
            public string SearchText { get; }
            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
        }

        private sealed class LocaleValueSnapshot
        {
            public LocaleValueSnapshot(
                LocalizationEditorLocale locale,
                LocalizationEditorEntry entry,
                bool isFallback,
                GUIContent label,
                string controlName)
            {
                Locale = locale;
                Entry = entry;
                IsFallback = isFallback;
                Label = label;
                ControlName = controlName;
            }

            public LocalizationEditorLocale Locale { get; }
            public LocalizationEditorEntry Entry { get; set; }
            public bool IsFallback { get; }
            public GUIContent Label { get; }
            public string ControlName { get; }
        }
    }
}
