using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationRouteRenameWindow : EditorWindow
    {
        private UnityUINavigationScreen _screen;
        private UINavigationCatalog _catalog;
        private string _resourceKey;
        private string _oldRoute;
        private string _newRoute;
        private UINavigationLayer _layer;
        private Vector2 _scroll;
        private UINavigationRouteMigrationUtility.Analysis _analysis;

        public static void Open(UnityUINavigationScreen screen)
        {
            if (screen == null || string.IsNullOrWhiteSpace(screen.Route))
            {
                return;
            }

            UINavigationRouteRenameWindow window =
                CreateInstance<UINavigationRouteRenameWindow>();
            window.titleContent = new GUIContent("Rename Screen Route");
            window._screen = screen;
            window._oldRoute = screen.Route;
            window._newRoute = screen.Route;
            window._layer = UINavigationLayer.Screen;
            window.RefreshAnalysis();
            window.ShowUtility();
            window.minSize = new Vector2(520f, 360f);
        }

        public static void Open(
            UINavigationCatalogEditorUtility.PopupOption owner)
        {
            if (owner.Catalog == null ||
                string.IsNullOrWhiteSpace(owner.Route))
            {
                return;
            }

            UINavigationRouteRenameWindow window =
                CreateInstance<UINavigationRouteRenameWindow>();
            window.titleContent = new GUIContent("Rename Popup Route");
            window._catalog = owner.Catalog;
            window._resourceKey = owner.ResourceKey;
            window._oldRoute = owner.Route;
            window._newRoute = owner.Route;
            window._layer = UINavigationLayer.Popup;
            window.RefreshAnalysis();
            window.ShowUtility();
            window.minSize = new Vector2(520f, 360f);
        }

        private void OnGUI()
        {
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            EditorUiLayout.DrawPageHeader(
                "Rename UI Navigation Route",
                "Rename changes the route definition and known serialized " +
                "[ScreenRoute]/[PopupRoute] references together. C# string " +
                "literals are reported but never edited automatically.");

            using (EditorUiPage.Card("Route"))
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.EnumPopup("Layer", _layer);
                    EditorGUILayout.TextField("Current Route", _oldRoute);
                }

                _newRoute = EditorGUILayout.TextField("New Route", _newRoute);

                string validation = GetValidationError(_newRoute);

                if (!string.IsNullOrEmpty(validation))
                {
                    EditorGUILayout.HelpBox(validation, MessageType.Error);
                }

                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawAnalysis();
                GUILayout.FlexibleSpace();

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Cancel",
                            EditorUiMetrics.StandardActionWidth))
                    {
                        Close();
                    }

                    using (new EditorGUI.DisabledScope(
                               !string.IsNullOrEmpty(validation) ||
                               EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        if (EditorUiLayout.CompactButton(
                                "Rename",
                                EditorUiMetrics.StandardActionWidth,
                                "Commit the route rename."))
                        {
                            Rename();
                        }
                    }
                }
            }
        }

        private void DrawAnalysis()
        {
            if (_analysis == null)
            {
                return;
            }

            using (EditorUiPage.Card("Migration Preview"))
            {
                EditorGUILayout.LabelField(
                    "Serialized References",
                    _analysis.SerializedReferences.Count.ToString());
                EditorGUILayout.LabelField(
                    "C# Files Requiring Review",
                    _analysis.CodeReferences.Count.ToString());
                EditorGUILayout.LabelField(
                    "Closed Scenes Requiring Review",
                    _analysis.UnloadedSceneReferences.Count.ToString());

                _scroll = EditorGUILayout.BeginScrollView(
                    _scroll,
                    GUILayout.MinHeight(100f));

                for (int index = 0;
                     index < _analysis.SerializedReferences.Count;
                     index++)
                {
                    EditorGUILayout.LabelField(
                        "Update: " +
                        _analysis.SerializedReferences[index].Label,
                        EditorStyles.miniLabel);
                }

                for (int index = 0;
                     index < _analysis.CodeReferences.Count;
                     index++)
                {
                    EditorGUILayout.LabelField(
                        "Code warning: " + _analysis.CodeReferences[index],
                        EditorStyles.miniLabel);
                }

                for (int index = 0;
                     index < _analysis.UnloadedSceneReferences.Count;
                     index++)
                {
                    EditorGUILayout.LabelField(
                        "Closed scene warning: " +
                        _analysis.UnloadedSceneReferences[index],
                        EditorStyles.miniLabel);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private string GetValidationError(string route)
        {
            if (string.IsNullOrWhiteSpace(route))
            {
                return "Route cannot be empty.";
            }

            if (!string.Equals(route, route.Trim(), StringComparison.Ordinal))
            {
                return "Route cannot start or end with whitespace.";
            }

            for (int index = 0; index < route.Length; index++)
            {
                if (char.IsWhiteSpace(route[index]))
                {
                    return "Route cannot contain whitespace.";
                }
            }

            if (string.Equals(route, _oldRoute, StringComparison.Ordinal))
            {
                return "Enter a different route.";
            }

            if (_layer == UINavigationLayer.Screen)
            {
                if (UINavigationRouteEditorUtility
                    .TryGetLoadedScreenRouteOwner(
                        route,
                        _screen,
                        out string owner))
                {
                    return $"Screen route '{route}' is already owned by " +
                           $"'{owner}'.";
                }

                return null;
            }

            UINavigationCatalogEditorUtility.PopupOption[] options =
                UINavigationCatalogEditorUtility.GetPopupOptions(null);

            for (int index = 0; index < options.Length; index++)
            {
                UINavigationCatalogEditorUtility.PopupOption option =
                    options[index];

                if (string.Equals(
                        option.Route,
                        route,
                        StringComparison.Ordinal) &&
                    !(option.Catalog == _catalog &&
                      string.Equals(
                          option.ResourceKey,
                          _resourceKey,
                          StringComparison.Ordinal)))
                {
                    return $"Popup route '{route}' is already owned by " +
                           $"'{option.Catalog.name}'.";
                }
            }

            return null;
        }

        private void Rename()
        {
            RefreshAnalysis();

            string warning =
                $"Rename '{_oldRoute}' to '{_newRoute}' and update " +
                $"{_analysis.SerializedReferences.Count} known serialized " +
                "reference(s)?";

            if (_analysis.CodeReferences.Count > 0 ||
                _analysis.UnloadedSceneReferences.Count > 0)
            {
                warning +=
                    "\n\nC# literals and references inside closed scenes " +
                    "listed in the preview will not be changed.";
            }

            if (!EditorUtility.DisplayDialog(
                    "Rename UI Navigation Route",
                    warning,
                    "Rename",
                    "Cancel"))
            {
                return;
            }

            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Rename UI Navigation Route");

            try
            {
                RenameDefinition();
                UINavigationRouteMigrationUtility.Apply(
                    _analysis,
                    _oldRoute,
                    _newRoute);
                AssetDatabase.SaveAssets();
                UINavigationCatalogEditorUtility.InvalidateCache();
                Undo.CollapseUndoOperations(undoGroup);
                Close();
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                EditorUtility.DisplayDialog(
                    "Rename UI Navigation Route",
                    exception.Message,
                    "OK");
            }
        }

        private void RenameDefinition()
        {
            if (_layer == UINavigationLayer.Screen)
            {
                if (_screen == null)
                {
                    throw new InvalidOperationException(
                        "The screen route owner is no longer available.");
                }

                Undo.RecordObject(_screen, "Rename Screen Route");
                using (SerializedObject serializedScreen =
                       new SerializedObject(_screen))
                {
                    serializedScreen.FindProperty("route").stringValue =
                        _newRoute;
                    serializedScreen.ApplyModifiedProperties();
                }
                EditorUtility.SetDirty(_screen);

                if (_screen.gameObject.scene.IsValid())
                {
                    UnityEditor.SceneManagement.EditorSceneManager
                        .MarkSceneDirty(_screen.gameObject.scene);
                }

                return;
            }

            if (_catalog == null)
            {
                throw new InvalidOperationException(
                    "The popup catalog is no longer available.");
            }

            Undo.RecordObject(_catalog, "Rename Popup Route");
            using (SerializedObject serializedCatalog =
                   new SerializedObject(_catalog))
            {
                SerializedProperty entries =
                    serializedCatalog.FindProperty("entries");

                for (int index = 0; index < entries.arraySize; index++)
                {
                    SerializedProperty entry =
                        entries.GetArrayElementAtIndex(index);
                    string resourceKey = entry
                        .FindPropertyRelative("resourceKey")
                        .stringValue;
                    string route = entry
                        .FindPropertyRelative("route")
                        .stringValue;

                    if (!string.Equals(
                            resourceKey,
                            _resourceKey,
                            StringComparison.Ordinal) ||
                        !string.Equals(
                            route,
                            _oldRoute,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    entry.FindPropertyRelative("route").stringValue = _newRoute;
                    serializedCatalog.ApplyModifiedProperties();
                    EditorUtility.SetDirty(_catalog);
                    return;
                }
            }

            throw new InvalidOperationException(
                "The popup catalog entry changed while this window was open.");
        }

        private void RefreshAnalysis()
        {
            _analysis = UINavigationRouteMigrationUtility.Analyze(
                _layer,
                _oldRoute);
        }
    }
}
