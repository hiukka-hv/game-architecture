#if UNITY_6000_3_OR_NEWER
using System;
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal static class SceneQuickAccessToolbar
    {
        private const string ElementId = "Unity Architect/Scenes";

        [MainToolbarElement(
            ElementId,
            defaultDockPosition = MainToolbarDockPosition.Left,
            defaultDockIndex = 20)]
        private static MainToolbarDropdown CreateControl()
        {
            return new MainToolbarDropdown(
                new MainToolbarContent(
                    "Scenes",
                    null,
                    "Open a scene from the default Scene Catalog."),
                ShowMenu);
        }

        private static void ShowMenu(Rect rect)
        {
            var menu = new GenericMenu();
            SceneCatalog catalog =
                SceneCatalogEditorUtility.FindDefaultCatalog();

            if (catalog == null)
            {
                menu.AddDisabledItem(
                    new GUIContent("No Scene Catalog found"));
            }
            else if (catalog.Scenes.Count == 0)
            {
                menu.AddDisabledItem(
                    new GUIContent("Scene Catalog is empty"));
            }
            else
            {
                string activePath = SceneManager.GetActiveScene().path;
                bool editorBusy = IsEditorBusy();

                for (int index = 0;
                     index < catalog.Scenes.Count;
                     index++)
                {
                    GameScene scene = catalog.Scenes[index];
                    string label = GetSceneLabel(scene, index);
                    bool active = TryGetScenePath(
                        scene,
                        out string scenePath) &&
                        string.Equals(
                            scenePath,
                            activePath,
                            StringComparison.OrdinalIgnoreCase);

                    if (scene == null || editorBusy)
                    {
                        menu.AddDisabledItem(
                            new GUIContent(label),
                            active);
                        continue;
                    }

                    GameScene capturedScene = scene;
                    menu.AddItem(
                        new GUIContent(label),
                        active,
                        () => SceneCatalogEditorUtility.OpenScene(
                            capturedScene));
                }
            }

            menu.AddSeparator(string.Empty);
            if (catalog == null)
            {
                menu.AddItem(
                    new GUIContent("Create Scene Catalog..."),
                    false,
                    CreateCatalog);
            }
            else
            {
                menu.AddItem(
                    new GUIContent("Select Scene Catalog"),
                    false,
                    () => SelectCatalog(catalog));
            }

            menu.DropDown(rect);
        }

        private static string GetSceneLabel(
            GameScene scene,
            int index)
        {
            if (scene == null)
            {
                return $"Missing Scene ({index + 1})";
            }

            string label = string.IsNullOrWhiteSpace(scene.name)
                ? scene.Id
                : scene.name;
            return string.IsNullOrWhiteSpace(label)
                ? $"Unnamed Scene ({index + 1})"
                : label;
        }

        private static bool TryGetScenePath(
            GameScene scene,
            out string scenePath)
        {
            scenePath = null;
            return scene != null &&
                   SceneCatalogEditorUtility.TryResolveScene(
                       scene,
                       out SceneAsset _,
                       out scenePath,
                       out string _,
                       out string _);
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private static void SelectCatalog(SceneCatalog catalog)
        {
            Selection.activeObject = catalog;
            EditorGUIUtility.PingObject(catalog);
        }

        private static void CreateCatalog()
        {
            try
            {
                SceneCatalogEditorUtility.CreateCatalogAsset();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Create Scene Catalog",
                    exception.Message,
                    "OK");
            }
        }
    }
}
#endif
