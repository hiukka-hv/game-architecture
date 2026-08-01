using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomEditor(typeof(LocalizationConfig))]
    public sealed class LocalizationConfigEditor : UnityEditor.Editor
    {
        private SerializedProperty _defaultLocale;
        private SerializedProperty _fallbackLocale;
        private SerializedProperty _tables;
        private string _filter = string.Empty;

        private void OnEnable()
        {
            _defaultLocale = serializedObject.FindProperty("defaultLocale");
            _fallbackLocale = serializedObject.FindProperty("fallbackLocale");
            _tables = serializedObject.FindProperty("tables");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Keys should remain stable. Every key must exist in the " +
                "fallback locale; other locales may use fallback values.",
                MessageType.Info);
            _filter = EditorGUILayout.TextField("Filter Entries", _filter);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(_defaultLocale);
                EditorGUILayout.PropertyField(_fallbackLocale);
                EditorGUILayout.Space(8f);

                for (int tableIndex = 0;
                     tableIndex < _tables.arraySize;
                     tableIndex++)
                {
                    SerializedProperty table =
                        _tables.GetArrayElementAtIndex(tableIndex);
                    SerializedProperty locale =
                        table.FindPropertyRelative("locale");
                    SerializedProperty entries =
                        table.FindPropertyRelative("entries");

                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            locale.stringValue = EditorGUILayout.TextField(
                                "Locale",
                                locale.stringValue);

                            if (GUILayout.Button("Remove", GUILayout.Width(72f)))
                            {
                                _tables.DeleteArrayElementAtIndex(tableIndex);
                                break;
                            }
                        }

                        EditorGUILayout.LabelField(
                            $"Entries ({entries.arraySize})",
                            EditorStyles.boldLabel);

                        for (int entryIndex = 0;
                             entryIndex < entries.arraySize;
                             entryIndex++)
                        {
                            SerializedProperty entry =
                                entries.GetArrayElementAtIndex(entryIndex);
                            SerializedProperty key =
                                entry.FindPropertyRelative("key");
                            SerializedProperty value =
                                entry.FindPropertyRelative("value");

                            if (!MatchesFilter(
                                    key.stringValue,
                                    value.stringValue))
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
                                        entries.DeleteArrayElementAtIndex(
                                            entryIndex);
                                        break;
                                    }
                                }

                                EditorGUILayout.PropertyField(value);
                            }
                        }

                        if (GUILayout.Button("Add Entry", GUILayout.Height(26f)))
                        {
                            int newIndex = entries.arraySize;
                            entries.InsertArrayElementAtIndex(newIndex);
                            SerializedProperty newEntry =
                                entries.GetArrayElementAtIndex(newIndex);
                            newEntry.FindPropertyRelative("key").stringValue =
                                string.Empty;
                            newEntry.FindPropertyRelative("value").stringValue =
                                string.Empty;
                        }
                    }
                }

                if (GUILayout.Button("Add Locale", GUILayout.Height(30f)))
                {
                    int newIndex = _tables.arraySize;
                    _tables.InsertArrayElementAtIndex(newIndex);
                    SerializedProperty newTable =
                        _tables.GetArrayElementAtIndex(newIndex);
                    newTable.FindPropertyRelative("locale").stringValue =
                        "new-locale";
                    newTable.FindPropertyRelative("entries").arraySize = 0;
                }
            }

            serializedObject.ApplyModifiedProperties();
            DrawCoverage();
            EditorGUILayout.Space(8f);

            if (GUILayout.Button("Validate Localization", GUILayout.Height(34f)))
            {
                ValidateConfig();
            }
        }

        private bool MatchesFilter(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(_filter))
            {
                return true;
            }

            return (key?.IndexOf(
                        _filter,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                   (value?.IndexOf(
                        _filter,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private void DrawCoverage()
        {
            try
            {
                LocalizationConfig config = (LocalizationConfig)target;
                IReadOnlyList<LocalizationTable> tables =
                    config.CreateTables();
                HashSet<string> allKeys =
                    new HashSet<string>(StringComparer.Ordinal);

                for (int tableIndex = 0;
                     tableIndex < tables.Count;
                     tableIndex++)
                {
                    foreach (string key in tables[tableIndex].Entries.Keys)
                    {
                        allKeys.Add(key);
                    }
                }

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField(
                    $"Coverage · {tables.Count} locales · {allKeys.Count} keys",
                    EditorStyles.boldLabel);

                for (int tableIndex = 0;
                     tableIndex < tables.Count;
                     tableIndex++)
                {
                    LocalizationTable table = tables[tableIndex];
                    int missing = allKeys.Count - table.Entries.Count;
                    EditorGUILayout.LabelField(
                        table.Locale,
                        missing == 0
                            ? $"{table.Entries.Count}/{allKeys.Count}"
                            : $"{table.Entries.Count}/{allKeys.Count} · " +
                              $"{missing} using fallback");
                }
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
                ((LocalizationConfig)target).Validate();
                EditorUtility.DisplayDialog(
                    "Localization",
                    "Localization config is valid.",
                    "OK");
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Localization Validation",
                    exception.Message,
                    "OK");
            }
        }
    }
}

