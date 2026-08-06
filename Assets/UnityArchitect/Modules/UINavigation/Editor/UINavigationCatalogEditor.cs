using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomEditor(typeof(UINavigationCatalog))]
    public sealed class UINavigationCatalogEditor : UnityEditor.Editor
    {
        private SerializedProperty _entries;

        private void OnEnable()
        {
            _entries = serializedObject.FindProperty("entries");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Catalog entries map stable UI IDs to Addressable prefabs. " +
                "Use one catalog per feature or scene to avoid a project-wide " +
                "authoring bottleneck.",
                MessageType.Info);

            DrawEntries();
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(8f);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button(
                        "Create Popup...",
                        GUILayout.Height(32f)))
                {
                    UINavigationPopupAuthoringWindow.Open(
                        (UINavigationCatalog)target);
                }

                if (GUILayout.Button(
                        "Add Selected Addressable Popups",
                        GUILayout.Height(30f)))
                {
                    AddSelectedAddressablePopups();
                }
            }

            if (GUILayout.Button(
                    "Validate Catalog",
                    GUILayout.Height(30f)))
            {
                ValidateCatalog();
            }
        }

        private void DrawEntries()
        {
            if (_entries.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "No popup entries. Mark popup prefabs Addressable, then " +
                    "create one here or add the selected Addressable prefabs.",
                    MessageType.None);
                return;
            }

            bool canMutate =
                !EditorApplication.isPlayingOrWillChangePlaymode;

            for (int index = 0; index < _entries.arraySize; index++)
            {
                SerializedProperty entry =
                    _entries.GetArrayElementAtIndex(index);
                SerializedProperty id =
                    entry.FindPropertyRelative("id");
                SerializedProperty displayName =
                    entry.FindPropertyRelative("displayName");
                SerializedProperty resourceKey =
                    entry.FindPropertyRelative("resourceKey");
                SerializedProperty loadPolicy =
                    entry.FindPropertyRelative("loadPolicy");
                SerializedProperty preloadMode =
                    entry.FindPropertyRelative("preloadMode");

                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(
                            string.IsNullOrWhiteSpace(
                                displayName.stringValue)
                                ? $"Popup {index + 1}"
                                : displayName.stringValue,
                            EditorStyles.boldLabel);

                        using (new EditorGUI.DisabledScope(!canMutate))
                        {
                            if (GUILayout.Button(
                                    "×",
                                    GUILayout.Width(28f)))
                            {
                                _entries.DeleteArrayElementAtIndex(index);
                                break;
                            }
                        }
                    }

                    using (new EditorGUI.DisabledScope(!canMutate))
                    {
                        EditorGUILayout.PropertyField(
                            displayName,
                            new GUIContent("Display Name"));
                    }

                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.ObjectField(
                            "Addressable Prefab",
                            UINavigationCatalogEditorUtility.LoadPrefab(
                                resourceKey.stringValue),
                            typeof(GameObject),
                            false);
                        EditorGUILayout.TextField(
                            "Stable ID",
                            id.stringValue);
                    }

                    using (new EditorGUI.DisabledScope(!canMutate))
                    {
                        EditorGUILayout.PropertyField(
                            loadPolicy,
                            new GUIContent("Load Policy"));
                        EditorGUILayout.PropertyField(
                            preloadMode,
                            new GUIContent("Preload Mode"));
                    }
                }
            }
        }

        private void AddSelectedAddressablePopups()
        {
            Undo.RecordObject(
                target,
                "Add Selected Addressable UI Popups");
            serializedObject.Update();

            List<string> warnings = new List<string>();
            int added =
                UINavigationCatalogEditorUtility
                    .AddSelectedAddressablePopups(
                    serializedObject,
                    warnings);

            string message = $"Added {added} popup entr" +
                             (added == 1 ? "y." : "ies.");

            if (warnings.Count > 0)
            {
                message += "\n\nWarnings:\n- " +
                           string.Join("\n- ", warnings);
            }

            EditorUtility.DisplayDialog(
                "Add Selected UI Popups",
                message,
                "OK");
        }

        private void ValidateCatalog()
        {
            List<string> errors =
                UINavigationCatalogEditorUtility.ValidateCatalog(
                    (UINavigationCatalog)target);

            EditorUtility.DisplayDialog(
                "UI Navigation Catalog Validation",
                errors.Count == 0
                    ? "Catalog and Addressable popup references are valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }
}
