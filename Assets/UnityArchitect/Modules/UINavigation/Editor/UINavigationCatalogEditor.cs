using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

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
                "Catalog entries map stable UI routes to Addressable prefabs. " +
                "Use one catalog per feature or scene to avoid a project-wide " +
                "authoring bottleneck.",
                MessageType.Info);

            DrawEntries();
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Catalog Actions");

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Create Popup...",
                EditorUiStyles.PrimaryButton);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Add Selected Popups",
                EditorUiStyles.CompactButton,
                136f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate Catalog",
                EditorUiStyles.CompactButton,
                112f);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawPopupDropField();

                if (EditorUiLayout.PrimaryButton(
                        "Create Popup...",
                        actionWidth))
                {
                    UINavigationPopupAuthoringWindow.Open(
                        (UINavigationCatalog)target);
                }

                if (EditorUiLayout.CompactButton(
                        "Add Selected Popups",
                        actionWidth))
                {
                    AddSelectedPopups();
                }
            }

            if (EditorUiLayout.CompactButton(
                    "Validate Catalog",
                    actionWidth))
            {
                ValidateCatalog();
            }
        }

        private void DrawEntries()
        {
            if (_entries.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "No popup entries. Drop a popup prefab below or create " +
                    "one with the guided workflow.",
                    MessageType.None);
                return;
            }

            bool canMutate =
                !EditorApplication.isPlayingOrWillChangePlaymode;

            for (int index = 0; index < _entries.arraySize; index++)
            {
                SerializedProperty entry =
                    _entries.GetArrayElementAtIndex(index);
                SerializedProperty route =
                    entry.FindPropertyRelative("route");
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
                            if (EditorUiLayout.CompactButton("×", 28f))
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
                    }

                    if (!string.IsNullOrWhiteSpace(route.stringValue))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            using (new EditorGUI.DisabledScope(true))
                            {
                                EditorGUILayout.Popup(
                                    "Route ID",
                                    0,
                                    new[] { route.stringValue });
                            }

                            using (new EditorGUI.DisabledScope(!canMutate))
                            {
                                if (EditorUiLayout.CompactButton(
                                        "Rename...",
                                        84f))
                                {
                                    serializedObject
                                        .ApplyModifiedProperties();

                                    if (TryGetPopupOwner(
                                            resourceKey.stringValue,
                                            route.stringValue,
                                            out UINavigationCatalogEditorUtility
                                                .PopupOption owner))
                                    {
                                        UINavigationRouteRenameWindow.Open(
                                            owner);
                                    }
                                }
                            }
                        }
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

        private void DrawPopupDropField()
        {
            EditorUiLayout.DrawSectionHeader("Add Existing Popup");
            EditorGUILayout.HelpBox(
                "Drag a prefab containing exactly one component derived " +
                "from UnityUINavigationPopup. A non-Addressable prefab is " +
                "added to the default Addressables group automatically.",
                MessageType.None);
            UnityUINavigationPopup droppedPopup =
                EditorGUILayout.ObjectField(
                    new GUIContent(
                        "Popup",
                        "Click to choose or drag a saved popup prefab."),
                    null,
                    typeof(UnityUINavigationPopup),
                    false,
                    GUILayout.Height(48f)) as UnityUINavigationPopup;

            if (droppedPopup == null)
            {
                return;
            }

            GameObject droppedPrefab = droppedPopup.gameObject;

            serializedObject.ApplyModifiedProperties();

            try
            {
                UINavigationCatalog catalog =
                    (UINavigationCatalog)target;
                UINavigationPopupRegistrationResult result =
                    UINavigationPopupRegistrationService.Execute(
                        new UINavigationPopupRegistrationRequest(
                            catalog,
                            droppedPrefab,
                            AddressableAssetSettingsDefaultObject.Settings
                                ?.DefaultGroup,
                            UINavigationPopupRegistrationService
                                .BuildDefaultAddress(droppedPrefab),
                            UINavigationCatalogEditorUtility
                                .BuildDefaultPopupRoute(droppedPrefab.name),
                            UINavigationLoadPolicy.KeepAlive,
                            UINavigationPreloadMode.None));

                Selection.activeObject = result.Prefab;
                EditorGUIUtility.PingObject(result.Prefab);
                Debug.Log(
                    result.Added
                        ? $"Registered popup '{result.Prefab.name}' with " +
                          $"route '{result.Route}'."
                        : $"Popup '{result.Prefab.name}' is already " +
                          $"registered with route '{result.Route}'.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Add UI Popup",
                    exception.Message,
                    "OK");
            }
            finally
            {
                serializedObject.Update();
                Repaint();
            }
        }

        private bool TryGetPopupOwner(
            string resourceKey,
            string route,
            out UINavigationCatalogEditorUtility.PopupOption owner)
        {
            UINavigationCatalogEditorUtility.PopupOption[] options =
                UINavigationCatalogEditorUtility.GetPopupOptions(null);

            for (int index = 0; index < options.Length; index++)
            {
                if (options[index].Catalog == target &&
                    string.Equals(
                        options[index].ResourceKey,
                        resourceKey,
                        StringComparison.Ordinal) &&
                    string.Equals(
                        options[index].Route,
                        route,
                        StringComparison.Ordinal))
                {
                    owner = options[index];
                    return true;
                }
            }

            owner = default;
            return false;
        }

        private void AddSelectedPopups()
        {
            List<string> warnings = new List<string>();
            int added =
                UINavigationCatalogEditorUtility
                    .AddSelectedPopups(
                    (UINavigationCatalog)target,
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
