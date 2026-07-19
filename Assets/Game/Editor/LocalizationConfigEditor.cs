using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;

namespace Game.Editor
{
    [CustomEditor(typeof(LocalizationConfig))]
    public sealed class LocalizationConfigEditor : UnityEditor.Editor
    {
        private SerializedProperty _defaultLocale;
        private SerializedProperty _fallbackLocale;
        private SerializedProperty _tables;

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
                "Keys should remain stable. Missing values fall back to the configured fallback locale.",
                MessageType.Info);

            EditorGUILayout.PropertyField(_defaultLocale);
            EditorGUILayout.PropertyField(_fallbackLocale);
            EditorGUILayout.Space(8f);

            for (int tableIndex = 0; tableIndex < _tables.arraySize; tableIndex++)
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

                        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                        {
                            using (new EditorGUILayout.HorizontalScope())
                            {
                                key.stringValue = EditorGUILayout.TextField(
                                    "Key",
                                    key.stringValue);

                                if (GUILayout.Button("×", GUILayout.Width(28f)))
                                {
                                    entries.DeleteArrayElementAtIndex(entryIndex);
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
                        newEntry.FindPropertyRelative("key").stringValue = string.Empty;
                        newEntry.FindPropertyRelative("value").stringValue = string.Empty;
                    }
                }
            }

            if (GUILayout.Button("Add Locale", GUILayout.Height(30f)))
            {
                int newIndex = _tables.arraySize;
                _tables.InsertArrayElementAtIndex(newIndex);
                SerializedProperty newTable =
                    _tables.GetArrayElementAtIndex(newIndex);
                newTable.FindPropertyRelative("locale").stringValue = "new-locale";
                newTable.FindPropertyRelative("entries").arraySize = 0;
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space(8f);

            if (GUILayout.Button("Validate Localization", GUILayout.Height(34f)))
            {
                ValidateConfig();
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
