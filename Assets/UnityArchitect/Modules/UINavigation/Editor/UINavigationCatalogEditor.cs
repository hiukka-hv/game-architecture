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
                        "Sync Addressable Popups",
                        GUILayout.Height(32f)))
                {
                    SyncAddressablePopups();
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
                    "use Sync Addressable Popups.",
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
                SerializedProperty preload =
                    entry.FindPropertyRelative("preload");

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
                            preload,
                            new GUIContent("Preload Asset"));
                    }
                }
            }
        }

        private void SyncAddressablePopups()
        {
            Undo.RecordObject(
                target,
                "Sync Addressable UI Popups");
            serializedObject.Update();

            List<string> warnings = new List<string>();
            int added =
                UINavigationCatalogEditorUtility.SyncAddressablePopups(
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
                "UI Navigation Catalog Sync",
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
