using System;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomEditor(typeof(UnityUINavigationPopup), true)]
    public sealed class UnityUINavigationPopupEditor : UnityEditor.Editor
    {
        private SerializedProperty _canvasGroup;
        private SerializedProperty _visualRoot;
        private SerializedProperty _transition;
        private SerializedProperty _hideWhenPaused;
        private SerializedProperty _popupCanvas;

        private void OnEnable()
        {
            _canvasGroup = serializedObject.FindProperty("canvasGroup");
            _visualRoot = serializedObject.FindProperty("visualRoot");
            _transition = serializedObject.FindProperty("transition");
            _hideWhenPaused = serializedObject.FindProperty("hideWhenPaused");
            _popupCanvas = serializedObject.FindProperty("popupCanvas");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "Script",
                    MonoScript.FromMonoBehaviour(
                        (UnityUINavigationPopup)target),
                    typeof(MonoScript),
                    false);
                EditorGUILayout.LabelField("Layer", "Popup");
            }

            DrawRouteOwnership();
            EditorGUILayout.PropertyField(_canvasGroup);
            EditorGUILayout.PropertyField(_visualRoot);
            EditorGUILayout.PropertyField(
                _transition,
                new GUIContent(
                    "Transition",
                    "None uses an immediate transition."));
            EditorGUILayout.PropertyField(_hideWhenPaused);
            EditorGUILayout.PropertyField(_popupCanvas);
            DrawPropertiesExcluding(
                serializedObject,
                "m_Script",
                "canvasGroup",
                "visualRoot",
                "transition",
                "hideWhenPaused",
                "popupCanvas");
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawRouteOwnership()
        {
            using (EditorUiPage.Card("Route Ownership"))
            {
                UnityUINavigationPopup popup =
                    (UnityUINavigationPopup)target;
                UINavigationCatalogEditorUtility.PopupOption[] owners =
                    UINavigationCatalogEditorUtility.GetPopupOwners(popup);

                if (owners.Length == 0)
                {
                    EditorGUILayout.HelpBox(
                        "This popup has no route because no " +
                        "UINavigationCatalog entry owns its Addressable prefab.",
                        MessageType.Warning);

                    using (new EditorGUI.DisabledScope(
                               EditorApplication.isPlayingOrWillChangePlaymode ||
                               !CanRegister(popup)))
                    {
                        if (EditorUiLayout.PrimaryButton(
                                "Register In Catalog..."))
                        {
                            ShowCatalogMenu(popup);
                        }
                    }

                    return;
                }

                if (owners.Length > 1)
                {
                    EditorGUILayout.HelpBox(
                        "This popup is owned by more than one catalog. Each " +
                        "Addressable popup prefab must have exactly one owner.",
                        MessageType.Error);
                }

                for (int index = 0; index < owners.Length; index++)
                {
                    UINavigationCatalogEditorUtility.PopupOption owner =
                        owners[index];

                    using (EditorUiPage.Card())
                    {
                        using (new EditorGUI.DisabledScope(true))
                        {
                            EditorGUILayout.ObjectField(
                                "Catalog",
                                owner.Catalog,
                                typeof(UINavigationCatalog),
                                false);
                        }

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            using (new EditorGUI.DisabledScope(true))
                            {
                                EditorGUILayout.Popup(
                                    "Route ID",
                                    0,
                                    new[] { owner.Route });
                            }

                            using (new EditorGUI.DisabledScope(
                                       EditorApplication
                                           .isPlayingOrWillChangePlaymode))
                            {
                                if (EditorUiLayout.CompactButton(
                                        "Rename...",
                                        84f))
                                {
                                    UINavigationRouteRenameWindow.Open(owner);
                                }
                            }
                        }
                    }
                }
            }
        }

        private static void ShowCatalogMenu(UnityUINavigationPopup popup)
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:UINavigationCatalog");
            GenericMenu menu = new GenericMenu();

            for (int index = 0; index < guids.Length; index++)
            {
                UINavigationCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(
                        AssetDatabase.GUIDToAssetPath(guids[index]));

                if (catalog == null)
                {
                    continue;
                }

                UINavigationCatalog captured = catalog;
                menu.AddItem(
                    new GUIContent(catalog.name),
                    false,
                    () => Register(popup, captured));
            }

            if (guids.Length == 0)
            {
                menu.AddDisabledItem(
                    new GUIContent("No UINavigationCatalog assets"));
            }

            menu.ShowAsContext();
        }

        private static void Register(
            UnityUINavigationPopup popup,
            UINavigationCatalog catalog)
        {
            GameObject prefab = GetPrefabRoot(popup);

            if (prefab == null)
            {
                EditorUtility.DisplayDialog(
                    "Register UI Popup",
                    "The popup must belong to a saved prefab asset before " +
                    "it can be registered.",
                    "OK");
                return;
            }

            try
            {
                UINavigationPopupRegistrationResult result =
                    UINavigationPopupRegistrationService.Execute(
                        new UINavigationPopupRegistrationRequest(
                            catalog,
                            prefab,
                            AddressableAssetSettingsDefaultObject.Settings
                                ?.DefaultGroup,
                            UINavigationPopupRegistrationService
                                .BuildDefaultAddress(prefab),
                            UINavigationCatalogEditorUtility
                                .BuildDefaultPopupRoute(prefab.name),
                            UINavigationLoadPolicy.KeepAlive,
                            UINavigationPreloadMode.None));
                Debug.Log(
                    result.Added
                        ? $"Registered popup '{prefab.name}' with route " +
                          $"'{result.Route}'."
                        : $"Popup '{prefab.name}' is already registered " +
                          $"with route '{result.Route}'.");
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Register UI Popup",
                    exception.Message,
                    "OK");
            }
        }

        private static bool CanRegister(UnityUINavigationPopup popup)
        {
            GameObject prefab = GetPrefabRoot(popup);
            return prefab != null &&
                   AddressableAssetSettingsDefaultObject.Settings != null;
        }

        private static GameObject GetPrefabRoot(UnityUINavigationPopup popup)
        {
            return UINavigationCatalogEditorUtility.GetPrefabAssetRoot(popup);
        }
    }
}
