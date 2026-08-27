using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    [CustomEditor(typeof(RemoteConfigConfig))]
    internal sealed class RemoteConfigConfigEditor : UnityEditor.Editor
    {
        private const int MaxVisibleRemoteValues = 25;

        private bool _showRemoteValues = true;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.LabelField(
                "Remote Config Asset",
                EditorStyles.boldLabel);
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
            }

            SerializedProperty entries =
                serializedObject.FindProperty("entries");
            EditorGUILayout.HelpBox(
                "Keys are shown here for quick inspection. Use Remote " +
                "Config Manager to create or edit typed fallbacks, " +
                "provider mappings, and Variable outputs.",
                MessageType.Info);
            DrawRemoteValueOverview(entries);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(
                        "Create Remote Value",
                        GUILayout.Height(34f)))
                {
                    RemoteConfigManagerWindow.OpenForCreation(
                        (RemoteConfigConfig)target);
                }

                if (GUILayout.Button(
                        "Open Remote Config Manager",
                        GUILayout.Height(34f)))
                {
                    RemoteConfigManagerWindow.Open(
                        (RemoteConfigConfig)target);
                }
            }

            if (GUILayout.Button("Validate"))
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

        private void DrawRemoteValueOverview(SerializedProperty entries)
        {
            _showRemoteValues = EditorGUILayout.Foldout(
                _showRemoteValues,
                $"Remote Values ({entries.arraySize})",
                true);
            if (!_showRemoteValues)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                if (entries.arraySize == 0)
                {
                    EditorGUILayout.LabelField(
                        "No remote values have been declared.",
                        EditorStyles.miniLabel);
                    return;
                }

                int visibleCount = Mathf.Min(
                    entries.arraySize,
                    MaxVisibleRemoteValues);
                for (int index = 0; index < visibleCount; index++)
                {
                    DrawRemoteValueRow(
                        entries.GetArrayElementAtIndex(index),
                        index);
                }

                int hiddenCount = entries.arraySize - visibleCount;
                if (hiddenCount > 0)
                {
                    EditorGUILayout.HelpBox(
                        $"{hiddenCount} more value(s). Open Remote Config " +
                        "Manager to search the complete list.",
                        MessageType.None);
                }
            }
        }

        private void DrawRemoteValueRow(
            SerializedProperty entry,
            int index)
        {
            string key = entry.FindPropertyRelative("key").stringValue;
            string displayKey = string.IsNullOrWhiteSpace(key)
                ? $"Untitled Value {index + 1}"
                : key.Trim();
            SerializedProperty type = entry.FindPropertyRelative("type");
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
                summary += "  ·  Provider mapping";
            }
            if (hasVariableOutput)
            {
                summary += "  ·  Variable output";
            }

            Rect row = GUILayoutUtility.GetRect(
                0f,
                24f,
                GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                GUI.Box(row, GUIContent.none, EditorStyles.helpBox);
                Rect keyRect = new Rect(
                    row.x + 7f,
                    row.y + 3f,
                    Mathf.Max(80f, row.width - 230f),
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(
                    keyRect,
                    new GUIContent(displayKey, displayKey),
                    EditorStyles.label);
                Rect summaryRect = new Rect(
                    Mathf.Max(keyRect.xMax + 4f, row.xMax - 220f),
                    row.y + 3f,
                    212f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(
                    summaryRect,
                    new GUIContent(summary, summary),
                    EditorStyles.miniLabel);
            }

            EditorGUIUtility.AddCursorRect(row, MouseCursor.Link);
            if (GUI.Button(row, GUIContent.none, GUIStyle.none))
            {
                RemoteConfigManagerWindow.Open(
                    (RemoteConfigConfig)target,
                    index);
            }
        }

        private void DrawCacheSettings()
        {
            SerializedProperty isCacheDisabled =
                serializedObject.FindProperty("isCacheDisabled");
            bool isCacheEnabled = !isCacheDisabled.boolValue;
            bool nextCacheEnabled = EditorGUILayout.Toggle(
                new GUIContent(
                    "Save Last Valid Values",
                    "Persist the last valid logical snapshot through the " +
                    "Save module."),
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
                    new GUIContent("Cache Key"));
            }
        }
    }
}
