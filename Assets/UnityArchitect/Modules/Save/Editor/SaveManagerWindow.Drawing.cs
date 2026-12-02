using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    public sealed partial class SaveManagerWindow : EditorWindow
    {
        private void DrawDirectoryToolbar()
        {
            EditorUiLayout.DrawReadOnlyField("Save Folder", _resolvedDirectory);

            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawRefreshAction();
                    DrawRevealAction();
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawImportAction();
                    DrawDeleteAllAction();
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawRefreshAction();
                DrawRevealAction();
                DrawImportAction();
                DrawDeleteAllAction();
            }
        }

        private void DrawRefreshAction()
        {
            if (EditorUiLayout.CompactButton(
                    "Refresh",
                    EditorUiMetrics.StandardActionWidth,
                    "Refresh Editor save slots."))
            {
                RefreshEntries();
            }
        }

        private void DrawRevealAction()
        {
            if (EditorUiLayout.CompactButton(
                    "Reveal",
                    EditorUiMetrics.StandardActionWidth,
                    "Reveal the Editor save folder."))
            {
                SaveEditorDataUtility.RevealSaveDirectory(_config);
            }
        }

        private void DrawImportAction()
        {
            using (new EditorGUI.DisabledScope(SaveEditorDataUtility.IsEditorBusy()))
            {
                if (EditorUiLayout.CompactButton(
                        "Import",
                        EditorUiMetrics.StandardActionWidth,
                        "Import a save file into this folder."))
                {
                    ImportSave();
                }
            }
        }

        private void DrawDeleteAllAction()
        {
            using (new EditorGUI.DisabledScope(SaveEditorDataUtility.IsEditorBusy() || _saveFileCount == 0))
            {
                if (EditorUiLayout.CompactButton(
                        "Delete All",
                        EditorUiMetrics.StandardActionWidth,
                        "Delete every Editor save after confirmation."))
                {
                    DeleteAll();
                }
            }
        }

        private void DrawSearch()
        {
            _search = EditorGUILayout.TextField(
                GUIContent.none,
                _search ?? string.Empty,
                EditorStyles.toolbarSearchField,
                SearchFieldOptions);
        }

        private void DrawEntryList(bool fixedWidth)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       fixedWidth
                           ? FixedEntryListOptions
                           : FlexibleEntryListOptions))
            {
                EditorGUILayout.LabelField(_slotCountContent, EditorStyles.boldLabel);
                DrawSearch();
                _listScroll = EditorGUILayout.BeginScrollView(_listScroll);

                IReadOnlyList<int> visibleIndices =
                    _entryFilter.GetVisibleIndices(_entries, _search, _entryVersion);
                for (int visibleIndex = 0;
                     visibleIndex < visibleIndices.Count;
                     visibleIndex++)
                {
                    SaveFileEntry entry =
                        _entries[visibleIndices[visibleIndex]];

                    bool selected = string.Equals(_selectedPath, entry.Path, StringComparison.OrdinalIgnoreCase);
                    if (EditorUiList.SelectableRow(
                            entry.PrimaryContent,
                            entry.SecondaryContent,
                            entry.BadgeContent,
                            selected))
                    {
                        _selectedPath = entry.Path;
                        _previewScroll = Vector2.zero;
                    }
                }

                if (visibleIndices.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        _entries.Count == 0
                            ? "No save slots found."
                            : "No save slot matches this search.",
                        MessageType.None);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedEntry()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                SaveFileEntry entry = GetSelectedEntry();
                if (entry == null)
                {
                    EditorGUILayout.HelpBox(
                        "Select a save slot to inspect its metadata and JSON payload.",
                        MessageType.None);
                    return;
                }

                EditorGUILayout.LabelField(entry.Key, EditorStyles.boldLabel);
                DrawMetric("Format", entry.Format);
                DrawMetric("Schema", entry.Schema);
                DrawMetric("Size", entry.SizeText);
                DrawMetric("Modified UTC", entry.ModifiedText);
                DrawMetric("Integrity", entry.Integrity);

                if (EditorGUIUtility.currentViewWidth < 420f)
                {
                    DrawEntryActionsStacked(entry);
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawExportAction(entry);
                        DrawCopyAction(entry);
                        DrawDeleteAction(entry);
                    }
                }

                EditorGUILayout.LabelField("Payload Preview", EditorStyles.boldLabel);
                _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll);
                EditorGUILayout.SelectableLabel(entry.Preview ?? string.Empty, EditorStyles.textArea, PayloadOptions);
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawEntryActionsStacked(SaveFileEntry entry)
        {
            if (GUILayout.Button("Export", ControlHeightOptions))
            {
                Export(entry);
            }

            using (new EditorGUI.DisabledScope(!entry.IsValid))
            {
                if (GUILayout.Button("Copy JSON", ControlHeightOptions))
                {
                    CopyJson(entry);
                }
            }

            using (new EditorGUI.DisabledScope(SaveEditorDataUtility.IsEditorBusy()))
            {
                if (GUILayout.Button("Delete", ControlHeightOptions))
                {
                    Delete(entry);
                }
            }
        }

        private void DrawExportAction(SaveFileEntry entry)
        {
            if (!EditorUiLayout.CompactButton("Export", EditorUiMetrics.StandardActionWidth, "Export this save slot."))
            {
                return;
            }

            Export(entry);
        }

        private void DrawCopyAction(SaveFileEntry entry)
        {
            using (new EditorGUI.DisabledScope(!entry.IsValid))
            {
                if (EditorUiLayout.CompactButton("Copy JSON", EditorUiMetrics.StandardActionWidth))
                {
                    CopyJson(entry);
                }
            }
        }

        private void DrawDeleteAction(SaveFileEntry entry)
        {
            using (new EditorGUI.DisabledScope(SaveEditorDataUtility.IsEditorBusy()))
            {
                if (EditorUiLayout.CompactButton("Delete", EditorUiMetrics.StandardActionWidth))
                {
                    Delete(entry);
                }
            }
        }

        private void CopyJson(SaveFileEntry entry)
        {
            EditorGUIUtility.systemCopyBuffer = entry.Preview;
            _status = $"Copied JSON for '{entry.Key}'.";
        }

        private static void DrawMetric(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, MetricLabelOptions);
                EditorGUILayout.SelectableLabel(value ?? "—", MetricValueOptions);
            }
        }

        private static string FormatBytes(long value)
        {
            if (value < 1024L)
            {
                return value + " B";
            }

            if (value < 1024L * 1024L)
            {
                return $"{value / 1024d:0.0} KB";
            }

            return $"{value / (1024d * 1024d):0.0} MB";
        }
    }
}
