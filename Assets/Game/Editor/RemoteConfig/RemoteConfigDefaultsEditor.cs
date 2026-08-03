using System;
using System.Collections.Generic;
using Game.RemoteConfig;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Editor
{
    [CustomEditor(typeof(RemoteConfigDefaults))]
    public sealed class RemoteConfigDefaultsEditor :
        UnityEditor.Editor
    {
        private SerializedProperty _cacheKey;
        private SerializedProperty _featureFlagPrefix;
        private SerializedProperty _entries;
        private string _filter = string.Empty;

        private void OnEnable()
        {
            _cacheKey = serializedObject.FindProperty("cacheKey");
            _featureFlagPrefix =
                serializedObject.FindProperty("featureFlagPrefix");
            _entries = serializedObject.FindProperty("entries");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Local defaults remain active when cache or remote fetch " +
                "is unavailable. Keys using the feature flag prefix must " +
                "contain Boolean values.",
                MessageType.Info);
            _filter = EditorGUILayout.TextField(
                "Filter Entries",
                _filter);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(_cacheKey);
                EditorGUILayout.PropertyField(_featureFlagPrefix);
                EditorGUILayout.Space(8f);

                for (int index = 0;
                     index < _entries.arraySize;
                     index++)
                {
                    SerializedProperty entry =
                        _entries.GetArrayElementAtIndex(index);
                    SerializedProperty key =
                        entry.FindPropertyRelative("key");
                    SerializedProperty description =
                        entry.FindPropertyRelative("description");

                    if (!MatchesFilter(
                            key.stringValue,
                            description.stringValue))
                    {
                        continue;
                    }

                    DrawEntry(entry, index);
                }

                if (GUILayout.Button(
                        "Add Remote Config Entry",
                        GUILayout.Height(30f)))
                {
                    AddEntry();
                }
            }

            serializedObject.ApplyModifiedProperties();
            DrawSummary();

            EditorGUILayout.Space(8f);
            if (GUILayout.Button(
                    "Validate Remote Config",
                    GUILayout.Height(34f)))
            {
                ValidateConfig();
            }
        }

        private void DrawEntry(
            SerializedProperty entry,
            int index)
        {
            SerializedProperty key =
                entry.FindPropertyRelative("key");
            SerializedProperty type =
                entry.FindPropertyRelative("type");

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
                        _entries.DeleteArrayElementAtIndex(index);
                        return;
                    }
                }

                EditorGUILayout.PropertyField(type);
                DrawTypedValue(entry, type);
                EditorGUILayout.PropertyField(
                    entry.FindPropertyRelative("description"));

                string issue = GetEntryIssue(index);
                if (!string.IsNullOrEmpty(issue))
                {
                    EditorGUILayout.HelpBox(
                        issue,
                        MessageType.Error);
                }
            }
        }

        private static void DrawTypedValue(
            SerializedProperty entry,
            SerializedProperty type)
        {
            RemoteConfigValueType valueType =
                (RemoteConfigValueType)type.enumValueIndex;

            switch (valueType)
            {
                case RemoteConfigValueType.String:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("stringValue"),
                        new GUIContent("Value"));
                    break;
                case RemoteConfigValueType.Boolean:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("booleanValue"),
                        new GUIContent("Value"));
                    break;
                case RemoteConfigValueType.Integer:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("integerValue"),
                        new GUIContent("Value"));
                    break;
                case RemoteConfigValueType.Number:
                    EditorGUILayout.PropertyField(
                        entry.FindPropertyRelative("numberValue"),
                        new GUIContent("Value"));
                    break;
                default:
                    EditorGUILayout.HelpBox(
                        $"Unsupported value type '{valueType}'.",
                        MessageType.Error);
                    break;
            }
        }

        private void AddEntry()
        {
            int index = _entries.arraySize;
            _entries.InsertArrayElementAtIndex(index);
            SerializedProperty entry =
                _entries.GetArrayElementAtIndex(index);

            entry.FindPropertyRelative("key").stringValue =
                string.Empty;
            entry.FindPropertyRelative("type").enumValueIndex =
                (int)RemoteConfigValueType.String;
            entry.FindPropertyRelative("stringValue").stringValue =
                string.Empty;
            entry.FindPropertyRelative("booleanValue").boolValue =
                false;
            entry.FindPropertyRelative("integerValue").longValue =
                0L;
            entry.FindPropertyRelative("numberValue").doubleValue =
                0d;
            entry.FindPropertyRelative("description").stringValue =
                string.Empty;
        }

        private bool MatchesFilter(
            string key,
            string description)
        {
            if (string.IsNullOrWhiteSpace(_filter))
            {
                return true;
            }

            return Contains(key, _filter) ||
                   Contains(description, _filter);
        }

        private static bool Contains(
            string value,
            string filter)
        {
            return (value?.IndexOf(
                        filter,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private string GetEntryIssue(int index)
        {
            SerializedProperty entry =
                _entries.GetArrayElementAtIndex(index);
            string rawKey =
                entry.FindPropertyRelative("key").stringValue;

            if (string.IsNullOrWhiteSpace(rawKey))
            {
                return $"Entry {index} has an empty key.";
            }

            string key = rawKey.Trim();
            for (int otherIndex = 0;
                 otherIndex < _entries.arraySize;
                 otherIndex++)
            {
                if (otherIndex == index)
                {
                    continue;
                }

                string otherKey = _entries
                    .GetArrayElementAtIndex(otherIndex)
                    .FindPropertyRelative("key")
                    .stringValue
                    ?.Trim();

                if (string.Equals(
                        key,
                        otherKey,
                        StringComparison.Ordinal))
                {
                    return $"Key '{key}' is registered more than once.";
                }
            }

            string prefix = _featureFlagPrefix.stringValue;
            if (!string.IsNullOrEmpty(prefix) &&
                key.StartsWith(prefix, StringComparison.Ordinal))
            {
                if (key.Length == prefix.Length)
                {
                    return $"Feature flag key '{key}' has no flag name.";
                }

                RemoteConfigValueType type =
                    (RemoteConfigValueType)entry
                        .FindPropertyRelative("type")
                        .enumValueIndex;
                if (type != RemoteConfigValueType.Boolean)
                {
                    return $"Feature flag key '{key}' must use Boolean.";
                }
            }

            return string.Empty;
        }

        private void DrawSummary()
        {
            try
            {
                ValidateEditorRules();
                IReadOnlyDictionary<string, RemoteConfigValue> values =
                    ((RemoteConfigDefaults)target).CreateValues();

                int featureFlags = 0;
                string prefix =
                    ((RemoteConfigDefaults)target).FeatureFlagPrefix;
                foreach (string key in values.Keys)
                {
                    if (key.StartsWith(
                            prefix,
                            StringComparison.Ordinal))
                    {
                        featureFlags++;
                    }
                }

                EditorGUILayout.HelpBox(
                    $"{values.Count} defaults · " +
                    $"{featureFlags} feature flags",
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
                ((RemoteConfigDefaults)target).Validate();
                ValidateEditorRules();
                EditorUtility.DisplayDialog(
                    "Remote Config",
                    "Remote Config defaults are valid.",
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

        private void ValidateEditorRules()
        {
            serializedObject.Update();

            for (int index = 0;
                 index < _entries.arraySize;
                 index++)
            {
                string issue = GetEntryIssue(index);
                if (!string.IsNullOrEmpty(issue))
                {
                    throw new InvalidOperationException(
                        issue);
                }
            }
        }
    }
}
