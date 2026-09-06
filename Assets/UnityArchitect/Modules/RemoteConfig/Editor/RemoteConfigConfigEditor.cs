using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    [CustomEditor(typeof(RemoteConfigConfig))]
    internal sealed class RemoteConfigConfigEditor : UnityEditor.Editor
    {
        private const int MaxVisibleRemoteValues = 25;
        private static readonly GUIContent SaveLastValuesContent =
            new GUIContent(
                "Save Last Valid Values",
                "Persist the last valid logical snapshot through the " +
                "Save module.");
        private static readonly GUIContent CacheKeyContent =
            new GUIContent("Cache Key");

        private bool _showRemoteValues = true;
        private readonly List<RowSnapshot> _rows = new List<RowSnapshot>();
        private readonly GUIContent _foldoutContent = new GUIContent();
        private string _hiddenRowsMessage = string.Empty;
        private bool _rowsDirty = true;

        private void OnEnable()
        {
            Undo.undoRedoPerformed += InvalidateRows;
            Undo.postprocessModifications += OnPostprocessModifications;
            EditorApplication.projectChanged += InvalidateRows;
            InvalidateRows();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= InvalidateRows;
            Undo.postprocessModifications -= OnPostprocessModifications;
            EditorApplication.projectChanged -= InvalidateRows;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorUiLayout.DrawSectionHeader("Remote Config Asset");
            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       EditorApplication.isCompiling ||
                       EditorApplication.isUpdating))
            {
                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("source"));
                DrawCacheSettings();
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                RemoteConfigKeyCache.Invalidate();
                InvalidateRows();
            }

            EnsureRowSnapshots();
            EditorGUILayout.HelpBox(
                "Keys are shown here for quick inspection. Use Remote " +
                "Config Manager to create or edit typed fallbacks, " +
                "provider mappings, and Variable outputs.",
                MessageType.Info);
            DrawRemoteValueOverview();

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Add",
                EditorUiStyles.CompactButton,
                96f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Manager",
                EditorUiStyles.CompactButton,
                96f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate",
                EditorUiStyles.CompactButton,
                EditorUiMetrics.StandardActionWidth);

            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                if (EditorUiLayout.CompactButton(
                        "Add",
                        actionWidth,
                        "Add a Remote Config value."))
                {
                    RemoteConfigManagerWindow.OpenForCreation(
                        (RemoteConfigConfig)target);
                }

                if (EditorUiLayout.CompactButton(
                        "Manager",
                        actionWidth,
                        "Open Remote Config Manager."))
                {
                    RemoteConfigManagerWindow.Open(
                        (RemoteConfigConfig)target);
                }
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Add",
                            actionWidth,
                            "Add a Remote Config value."))
                    {
                        RemoteConfigManagerWindow.OpenForCreation(
                            (RemoteConfigConfig)target);
                    }

                    if (EditorUiLayout.CompactButton(
                            "Manager",
                            actionWidth,
                            "Open Remote Config Manager."))
                    {
                        RemoteConfigManagerWindow.Open(
                            (RemoteConfigConfig)target);
                    }
                }
            }

            if (EditorUiLayout.CompactButton(
                    "Validate",
                    actionWidth))
            {
                try
                {
                    ((RemoteConfigConfig)target).Validate();
                    EditorUtility.DisplayDialog(
                        "Remote Config",
                        "Remote Config is valid.",
                        "OK");
                }
                catch (Exception exception)
                {
                    EditorUtility.DisplayDialog(
                        "Remote Config Validation",
                        exception.Message,
                        "OK");
                }
            }
        }

        private void DrawRemoteValueOverview()
        {
            _showRemoteValues = EditorGUILayout.Foldout(
                _showRemoteValues,
                _foldoutContent,
                true);
            if (!_showRemoteValues)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (_rows.Count == 0)
                {
                    EditorGUILayout.LabelField(
                        "No remote values have been declared.",
                        EditorStyles.miniLabel);
                    return;
                }

                int visibleCount = Mathf.Min(
                    _rows.Count,
                    MaxVisibleRemoteValues);
                for (int index = 0; index < visibleCount; index++)
                {
                    DrawRemoteValueRow(_rows[index]);
                }

                int hiddenCount = _rows.Count - visibleCount;
                if (hiddenCount > 0)
                {
                    EditorGUILayout.HelpBox(
                        _hiddenRowsMessage,
                        MessageType.None);
                }
            }
        }

        private void DrawRemoteValueRow(
            RowSnapshot row)
        {
            if (EditorUiList.SelectableRow(
                    row.Primary,
                    row.Secondary,
                    null,
                    false))
            {
                RemoteConfigManagerWindow.Open(
                    (RemoteConfigConfig)target,
                    row.Index);
            }
        }

        private void EnsureRowSnapshots()
        {
            if (!_rowsDirty)
            {
                return;
            }

            serializedObject.UpdateIfRequiredOrScript();
            SerializedProperty entries =
                serializedObject.FindProperty("entries");
            _rows.Clear();
            int count = entries?.arraySize ?? 0;
            for (int index = 0; index < count; index++)
            {
                SerializedProperty entry =
                    entries.GetArrayElementAtIndex(index);
                string key = entry.FindPropertyRelative("key").stringValue;
                string displayKey = string.IsNullOrWhiteSpace(key)
                    ? $"Untitled Value {index + 1}"
                    : key.Trim();
                SerializedProperty type =
                    entry.FindPropertyRelative("type");
                string typeName = type.enumValueIndex >= 0 &&
                                  type.enumValueIndex <
                                  type.enumDisplayNames.Length
                    ? type.enumDisplayNames[type.enumValueIndex]
                    : "Unknown";
                bool hasProviderMapping =
                    !string.IsNullOrWhiteSpace(
                        entry.FindPropertyRelative("androidKeyOverride")
                            .stringValue) ||
                    !string.IsNullOrWhiteSpace(
                        entry.FindPropertyRelative("iosKeyOverride")
                            .stringValue);
                bool hasVariableOutput = entry
                    .FindPropertyRelative("writeToVariable").boolValue;
                string summary = typeName;
                if (hasProviderMapping)
                {
                    summary += " · Provider mapping";
                }
                if (hasVariableOutput)
                {
                    summary += " · Variable output";
                }

                _rows.Add(
                    new RowSnapshot(
                        index,
                        new GUIContent(displayKey, key),
                        new GUIContent(summary, summary)));
            }

            _foldoutContent.text = $"Remote Values ({count})";
            _foldoutContent.tooltip =
                "Read-only summary of declared Remote Config values.";
            int hiddenCount = Mathf.Max(0, count - MaxVisibleRemoteValues);
            _hiddenRowsMessage = hiddenCount > 0
                ? $"{hiddenCount} more value(s). Open Remote Config " +
                  "Manager to search the complete list."
                : string.Empty;
            _rowsDirty = false;
        }

        private void InvalidateRows()
        {
            _rowsDirty = true;
            Repaint();
        }

        private UndoPropertyModification[] OnPostprocessModifications(
            UndoPropertyModification[] modifications)
        {
            if (modifications == null)
            {
                return modifications;
            }

            for (int index = 0; index < modifications.Length; index++)
            {
                if (modifications[index].currentValue?.target == target)
                {
                    InvalidateRows();
                    break;
                }
            }

            return modifications;
        }

        private sealed class RowSnapshot
        {
            public RowSnapshot(
                int index,
                GUIContent primary,
                GUIContent secondary)
            {
                Index = index;
                Primary = primary;
                Secondary = secondary;
            }

            public int Index { get; }

            public GUIContent Primary { get; }

            public GUIContent Secondary { get; }
        }

        private void DrawCacheSettings()
        {
            SerializedProperty isCacheDisabled =
                serializedObject.FindProperty("isCacheDisabled");
            bool isCacheEnabled = !isCacheDisabled.boolValue;
            bool nextCacheEnabled = EditorGUILayout.Toggle(
                SaveLastValuesContent,
                isCacheEnabled);
            if (nextCacheEnabled != isCacheEnabled)
            {
                isCacheDisabled.boolValue = !nextCacheEnabled;
                isCacheEnabled = nextCacheEnabled;
            }

            if (isCacheEnabled)
            {
                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("cacheKey"),
                    CacheKeyContent);
            }
        }
    }
}
