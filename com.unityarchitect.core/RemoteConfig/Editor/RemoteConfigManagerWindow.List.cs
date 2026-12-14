using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    public sealed partial class RemoteConfigManagerWindow : EditorWindow
    {
        private void DrawRemoteValues(SerializedProperty entries)
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            if (EditorGUIUtility.currentViewWidth < WideValuesThreshold)
            {
                DrawRemoteValueList(entries, false);
                GUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawSelectedEntry(entries);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawRemoteValueList(entries, true);
                GUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawSelectedEntry(entries);
            }
        }

        private void DrawRemoteValueList(SerializedProperty entries, bool fixedWidth)
        {
            using (EditorUiPage.Card(null, fixedWidth
                           ? FixedValueListOptions
                           : FlexibleValueListOptions))
            {
                EditorUiLayout.DrawSectionHeader(_remoteValuesTitleContent.text);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _filter = EditorGUILayout.TextField(GUIContent.none, _filter, EditorStyles.toolbarSearchField);
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_filter)))
                    {
                        if (GUILayout.Button("Clear", EditorStyles.toolbarButton, ClearButtonOptions))
                        {
                            _filter = string.Empty;
                            GUI.FocusControl(null);
                        }
                    }
                }

                bool isFiltering =
                    !string.IsNullOrWhiteSpace(_filter);
                _entryListScroll = EditorGUILayout.BeginScrollView(_entryListScroll);
                bool anyVisible = false;
                if (_entryDraft != null || isFiltering)
                {
                    if (_entryDraft != null)
                    {
                        DrawDraftRow();
                        anyVisible = true;
                    }
                    IReadOnlyList<int> visibleIndices =
                        _entrySearchFilter.GetVisibleIndices(_entrySnapshots, _filter, _entrySnapshotVersion);
                    for (int visibleIndex = 0;
                         visibleIndex < visibleIndices.Count;
                         visibleIndex++)
                    {
                        anyVisible = true;
                        DrawEntryRow(visibleIndices[visibleIndex]);
                    }
                }
                else if (_entryList != null)
                {
                    _entryList.DoLayoutList();
                    anyVisible = entries.arraySize > 0;
                }

                if (!anyVisible)
                {
                    EditorGUILayout.HelpBox(
                        entries.arraySize == 0
                            ? "No remote values have been declared."
                            : "No remote values match the search.",
                        MessageType.None);
                }
                EditorGUILayout.EndScrollView();

                if (isFiltering && entries.arraySize > 1)
                {
                    EditorGUILayout.LabelField("Clear search to drag and reorder values.", EditorStyles.miniLabel);
                }

                using (new EditorGUI.DisabledScope(_entryDraft != null))
                {
                    if (EditorUiLayout.PrimaryButton("Add Value"))
                    {
                        BeginEntryCreation();
                    }
                }
            }
        }

        private void DrawEntryRow(int index)
        {
            if (index < 0 || index >= _entrySnapshots.Count)
            {
                return;
            }

            EntryListSnapshot snapshot = _entrySnapshots[index];
            bool selected = index == _selectedEntryIndex;
            if (EditorUiList.SelectableRow(snapshot.Primary, snapshot.Secondary, null, selected, _entryDraft == null))
            {
                _selectedEntryIndex = index;
                if (_entryList != null)
                {
                    _entryList.index = index;
                }
                GUI.FocusControl(null);
            }
        }

        private void DrawReorderableEntryRow(Rect row, int index, bool isActive, bool isFocused)
        {
            if (_entryList == null ||
                index < 0 ||
                index >= _entryList.serializedProperty.arraySize)
            {
                return;
            }

            if (index >= _entrySnapshots.Count)
            {
                return;
            }

            EntryListSnapshot snapshot = _entrySnapshots[index];
            EditorUiList.RowLayout layout =
                EditorUiList.CalculateRowLayout(row, EditorGUIUtility.singleLineHeight, true);
            EditorGUI.LabelField(layout.Primary, snapshot.Primary, EditorUiStyles.ListPrimary);
            EditorGUI.LabelField(layout.Secondary, snapshot.Secondary, EditorUiStyles.ListSecondary);
        }

        private void ConfigureEntryList()
        {
            if (_serializedConfig == null)
            {
                _entryList = null;
                return;
            }

            SerializedProperty entries =
                _serializedConfig.FindProperty("entries");
            _entryList = new ReorderableList(_serializedConfig, entries, true, false, false, false)
            {
                elementHeight = EditorUiList.GetRowHeight(true),
                index = _selectedEntryIndex,
                drawElementCallback = DrawReorderableEntryRow
            };
            _entryList.onSelectCallback = list =>
            {
                _selectedEntryIndex = list.index;
                GUI.FocusControl(null);
            };
            _entryList.onReorderCallback = list =>
            {
                _selectedEntryIndex = list.index;
                RebuildEntrySnapshots();
                ValidateSelected();
            };
        }

        private void RebuildEntrySnapshots()
        {
            _entrySnapshots.Clear();
            int platformOverrideCount = 0;
            int outputCount = 0;
            if (_serializedConfig != null)
            {
                SerializedProperty entries =
                    _serializedConfig.FindProperty("entries");
                for (int index = 0; index < entries.arraySize; index++)
                {
                    SerializedProperty entry =
                        entries.GetArrayElementAtIndex(index);
                    string key = entry.FindPropertyRelative("key").stringValue;
                    RemoteConfigValueType type = (RemoteConfigValueType)entry
                        .FindPropertyRelative("type").enumValueIndex;
                    bool hasPlatformOverride =
                        !string.IsNullOrWhiteSpace(
                            entry.FindPropertyRelative("androidKeyOverride")
                                .stringValue) ||
                        !string.IsNullOrWhiteSpace(entry.FindPropertyRelative("iosKeyOverride") .stringValue);
                    bool writesToVariable = entry
                        .FindPropertyRelative("writeToVariable").boolValue;
                    if (hasPlatformOverride)
                    {
                        platformOverrideCount++;
                    }
                    if (writesToVariable)
                    {
                        outputCount++;
                    }
                    string display = string.IsNullOrWhiteSpace(key)
                        ? $"Untitled Value {index + 1}"
                        : key.Trim();
                    string summary = writesToVariable
                        ? $"{type} · Variable output"
                        : $"{type} · Direct access";
                    if (hasPlatformOverride)
                    {
                        summary += " · Platform keys";
                    }

                    string description = entry
                        .FindPropertyRelative("description").stringValue ??
                        string.Empty;
                    _entrySnapshots.Add(new EntryListSnapshot( display, summary, description));
                }

                SerializedProperty source =
                    _serializedConfig.FindProperty("source");
                string providerName = source.objectReferenceValue == null
                    ? _serializedConfig.FindProperty("isCacheDisabled").boolValue
                        ? "Local fallback"
                        : "Local fallback + cache"
                    : source.objectReferenceValue.name;
                _providerSummaryContent.text = providerName;
                _providerSummaryContent.tooltip = providerName;
            }
            else
            {
                _providerSummaryContent.text = "No asset selected";
                _providerSummaryContent.tooltip = string.Empty;
            }

            _setupSummaryContent.text =
                $"{_entrySnapshots.Count} values · {outputCount} outputs · " +
                $"{platformOverrideCount} platform keys";
            _setupSummaryContent.tooltip = _setupSummaryContent.text;
            _remoteValuesTitleContent.text =
                $"Remote Values ({_entrySnapshots.Count})";

            _entrySnapshotVersion++;
            _entrySearchFilter.Invalidate();
            _validatedDraftEntriesVersion = -1;
        }

        private static bool MatchesEntrySearch(EntryListSnapshot entry, string filter)
        {
            return Contains(entry.Primary.text, filter) ||
                   Contains(entry.Secondary.text, filter) ||
                   Contains(entry.Description, filter);
        }

        private static bool Contains(string value, string filter)
        {
            return value?.IndexOf(
                filter,
                StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class EntryListSnapshot
        {
            public EntryListSnapshot(string key, string summary, string description)
            {
                Primary = new GUIContent(key, key);
                Secondary = new GUIContent(summary, summary);
                Description = description ?? string.Empty;
            }

            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public string Description { get; }
        }
    }
}
