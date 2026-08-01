using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.FeatureFlags;

namespace UnityArchitect.Platforms.Unity.FeatureFlags.Editor
{
    [CustomEditor(typeof(FeatureFlagConfig))]
    public sealed class FeatureFlagConfigEditor : UnityEditor.Editor
    {
        private SerializedProperty _flags;
        private string _filter = string.Empty;

        private void OnEnable()
        {
            _flags = serializedObject.FindProperty("flags");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Defaults are the lowest-priority value. Remote values " +
                "override defaults; local debug overrides have highest priority.",
                MessageType.Info);
            _filter = EditorGUILayout.TextField("Filter Flags", _filter);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                for (int index = 0; index < _flags.arraySize; index++)
                {
                    SerializedProperty entry =
                        _flags.GetArrayElementAtIndex(index);
                    SerializedProperty key =
                        entry.FindPropertyRelative("key");
                    SerializedProperty defaultValue =
                        entry.FindPropertyRelative("defaultValue");
                    SerializedProperty description =
                        entry.FindPropertyRelative("description");

                    if (!MatchesFilter(
                            key.stringValue,
                            description.stringValue))
                    {
                        continue;
                    }

                    using (new EditorGUILayout.VerticalScope(
                               EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            key.stringValue = EditorGUILayout.TextField(
                                "Key",
                                key.stringValue);

                            if (GUILayout.Button("×", GUILayout.Width(28f)))
                            {
                                _flags.DeleteArrayElementAtIndex(index);
                                break;
                            }
                        }

                        EditorGUILayout.PropertyField(defaultValue);
                        EditorGUILayout.PropertyField(description);
                    }
                }

                if (GUILayout.Button("Add Flag", GUILayout.Height(30f)))
                {
                    int index = _flags.arraySize;
                    _flags.InsertArrayElementAtIndex(index);
                    SerializedProperty entry =
                        _flags.GetArrayElementAtIndex(index);
                    entry.FindPropertyRelative("key").stringValue =
                        "feature.new";
                    entry.FindPropertyRelative("defaultValue").boolValue =
                        false;
                    entry.FindPropertyRelative("description").stringValue =
                        string.Empty;
                }
            }

            serializedObject.ApplyModifiedProperties();
            DrawSummary();

            EditorGUILayout.Space(8f);
            if (GUILayout.Button(
                    "Validate Feature Flags",
                    GUILayout.Height(34f)))
            {
                ValidateConfig();
            }
        }

        private bool MatchesFilter(string key, string description)
        {
            if (string.IsNullOrWhiteSpace(_filter))
            {
                return true;
            }

            return (key?.IndexOf(
                        _filter,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (description?.IndexOf(
                        _filter,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private void DrawSummary()
        {
            try
            {
                IReadOnlyDictionary<string, bool> defaults =
                    ((FeatureFlagConfig)target).CreateDefaults();
                int enabled = 0;

                foreach (bool value in defaults.Values)
                {
                    if (value)
                    {
                        enabled++;
                    }
                }

                EditorGUILayout.HelpBox(
                    $"{defaults.Count} flags · {enabled} default ON · " +
                    $"{defaults.Count - enabled} default OFF",
                    MessageType.None);
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }

        private void ValidateConfig()
        {
            try
            {
                ((FeatureFlagConfig)target).Validate();
                EditorUtility.DisplayDialog(
                    "Feature Flags",
                    "Feature flag config is valid.",
                    "OK");
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Feature Flag Validation",
                    exception.Message,
                    "OK");
            }
        }
    }
}

