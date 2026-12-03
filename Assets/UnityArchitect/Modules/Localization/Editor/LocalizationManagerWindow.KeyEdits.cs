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
    public sealed partial class LocalizationManagerWindow
    {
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
    }
}
