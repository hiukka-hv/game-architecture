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
        private void SelectConfig(LocalizationConfig config)
        {
            CancelDocumentRefresh();
            ResetSelectedKeyRename();
            SaveEditorState();
            _translationGeneration++;
            _isTranslating = false;
            _config = config;
            LocalizationConfigEditorUtility.SetActiveConfig(config);
            _document = config == null
                ? null
                : LocalizationConfigEditorUtility.ReadDocument(config);
            _savedDocument = _document?.Clone();
            _csvPreview = null;
            ResetCsvSelectionCache();
            ClearTranslationPreview();
            SetFontProfile(LocalizationFontCoverageUtility.FindProfile(config));
            _fontReport = null;
            hasUnsavedChanges = false;
            _status = config == null
                ? "Select or create a LocalizationConfig."
                : $"Loaded {AssetDatabase.GetAssetPath(config)}";

            if (_document != null)
            {
                _translationSource = _document.FallbackLocale;
                LoadEditorState();
                ReconcileEditorState();
            }
            else
            {
                RebuildLocaleList();
                RebuildLocaleValueRows();
                RefreshTranslationEstimate();
            }
            Repaint();
        }

        private void CreateConfig()
        {
            if (!CanLeaveCurrentDocument())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Localization Config",
                "LocalizationConfig",
                "asset",
                "Choose where to save the localization config.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Execute(() => SelectConfig( LocalizationConfigEditorUtility.CreateConfig(path)), false);
        }

        private bool TrySaveDocument()
        {
            if (_config == null || _document == null)
            {
                return true;
            }

            try
            {
                LocalizationConfigEditorUtility.ApplyDocument(_config, _document, "Update Localization", true);
                _savedDocument = _document.Clone();
                hasUnsavedChanges = false;
                _status = "Localization asset saved.";
                return true;
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception);
                Repaint();
                return false;
            }
        }

        private bool CanLeaveCurrentDocument()
        {
            RefreshDirtyState();
            if (!hasUnsavedChanges)
            {
                return true;
            }

            int result = EditorUtility.DisplayDialogComplex(
                "Unsaved Localization Changes",
                "Save changes before leaving this LocalizationConfig?",
                "Save",
                "Cancel",
                "Discard");
            if (result == 0)
            {
                return TrySaveDocument();
            }
            if (result == 2)
            {
                hasUnsavedChanges = false;
                return true;
            }
            return false;
        }

        private void RefreshDirtyState()
        {
            hasUnsavedChanges = _document != null &&
                                _savedDocument != null &&
                                !_document.ContentEquals(_savedDocument);
        }

        private void ReconcileEditorState()
        {
            RebuildLocaleList();
            RebuildKeyRows();
            if (_localeNames.Length == 0)
            {
                return;
            }

            if (_document.FindLocale(_translationSource) == null)
            {
                _translationSource = _document.FallbackLocale;
            }

            List<string> keys = _document.GetAllKeys();
            if (keys.Count == 0)
            {
                SelectKey(string.Empty);
            }
            else if (!keys.Contains(_selectedKey))
            {
                SelectKey(keys[0]);
            }
            else
            {
                if (!_isRenamingSelectedKey)
                {
                    _renamedKey = _selectedKey;
                }
            }

            RebuildLocaleValueRows();
            RefreshTranslationEstimate();
        }

        private void LoadEditorState()
        {
            string prefix = GetStateKeyPrefix();
            _selectedTab = (ManagerTab)Mathf.Clamp(EditorPrefs.GetInt(prefix + "Tab", 0), 0, 3);
            _selectedKey = EditorPrefs.GetString(prefix + "SelectedKey", string.Empty);
            _filter = EditorPrefs.GetString(prefix + "Filter", string.Empty);
            _translationSource = EditorPrefs.GetString(prefix + "Source", _document.FallbackLocale);
            _showGoogleCredentials = EditorPrefs.GetBool(
                prefix + "GoogleCredentials",
                string.IsNullOrEmpty(EffectiveApiKey));
        }

        private void SaveEditorState()
        {
            if (_config == null)
            {
                return;
            }

            string prefix = GetStateKeyPrefix();
            EditorPrefs.SetInt(prefix + "Tab", (int)_selectedTab);
            EditorPrefs.SetString(prefix + "SelectedKey", _selectedKey ?? string.Empty);
            EditorPrefs.SetString(prefix + "Filter", _filter ?? string.Empty);
            EditorPrefs.SetString(prefix + "Source", _translationSource ?? string.Empty);
            EditorPrefs.SetBool(prefix + "GoogleCredentials", _showGoogleCredentials);
        }

        private string GetStateKeyPrefix()
        {
            string path = AssetDatabase.GetAssetPath(_config);
            string guid = AssetDatabase.AssetPathToGUID(path);
            return StatePrefix + guid + ".";
        }

        private void Execute(Action action, bool markDocumentChanged = true)
        {
            try
            {
                action();
                if (markDocumentChanged)
                {
                    MarkDocumentChanged();
                }
                else
                {
                    Repaint();
                }
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception);
            }
        }

        private void MarkDocumentChanged(bool reconcileEditorState = false)
        {
            CancelDocumentRefresh();
            CancelActiveTranslation("Localization data changed during translation.");
            if (_document != null)
            {
                _document.Touch();
                _localeNames = _document.GetLocaleNames();
                if (reconcileEditorState)
                {
                    ReconcileEditorState();
                }
                else
                {
                    RebuildKeyRows();
                }
            }

            RefreshDirtyState();
            Repaint();
        }

        private void ScheduleDocumentRefresh()
        {
            if (_document == null)
            {
                return;
            }

            CancelActiveTranslation("Localization data changed during translation.");
            _document.Touch();
            hasUnsavedChanges = true;
            _documentRefreshDueTime =
                EditorApplication.timeSinceStartup +
                DocumentRefreshDebounceSeconds;
            if (_documentRefreshScheduled)
            {
                return;
            }

            _documentRefreshScheduled = true;
            EditorApplication.update += RefreshDocumentWhenDue;
        }

        private void RefreshDocumentWhenDue()
        {
            if (EditorApplication.timeSinceStartup <
                _documentRefreshDueTime)
            {
                return;
            }

            CancelDocumentRefresh();
            RebuildKeyRows();
            RefreshDirtyState();
            Repaint();
        }

        private void CancelDocumentRefresh()
        {
            if (!_documentRefreshScheduled)
            {
                return;
            }

            _documentRefreshScheduled = false;
            EditorApplication.update -= RefreshDocumentWhenDue;
        }

        private static bool IsEditorBusy()
        {
            return EditorUiProperty.IsAuthoringBusy();
        }

        private static string GetEditingLockMessage()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "Editing is locked while Play Mode is active or " +
                       "changing. Stop Play Mode to edit localization.";
            }

            if (EditorApplication.isCompiling)
            {
                return "Editing is locked while scripts are compiling.";
            }

            return "Editing is temporarily locked while Unity refreshes " +
                   "project assets.";
        }
    }
}
