using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    [InitializeOnLoad]
    internal static class SceneQuickAccessToolbar
    {
        private static readonly List<string> RegisteredPaths = new List<string>();
        private static readonly Action<string, string, bool, int, Action, Func<bool>> AddItem;
        private static readonly Action<string> RemoveItem;

        static SceneQuickAccessToolbar()
        {
            // Unity 6.3 exposes dynamic native menus only through internal APIs.
            MethodInfo add = typeof(Menu).GetMethod("AddMenuItem",
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo remove = typeof(Menu).GetMethod("RemoveMenuItem",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (add == null || remove == null)
            {
                Debug.LogWarning("Dynamic Scenes menu is unavailable. Use Scenes/Open Scene Catalog.");
                return;
            }

            AddItem = (Action<string, string, bool, int, Action, Func<bool>>)Delegate.CreateDelegate(
                typeof(Action<string, string, bool, int, Action, Func<bool>>), add);
            RemoveItem = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), remove);
            EditorApplication.projectChanged += QueueRefresh;
            SceneCatalogEditorUtility.ActiveSelectionChanged += QueueRefresh;
            Undo.undoRedoPerformed += QueueRefresh;
            Undo.postprocessModifications += OnModified;
            QueueRefresh();
        }

        [MenuItem("Scenes/Play or Stop", false, 0)]
        private static void TogglePlay()
        {
            EditorApplication.ExecuteMenuItem("Edit/Play");
        }

        [MenuItem("Scenes/Play or Stop", true)]
        private static bool CanTogglePlay()
        {
            Menu.SetChecked("Scenes/Play or Stop", EditorApplication.isPlaying);
            return !EditorApplication.isCompiling && !EditorApplication.isUpdating;
        }

        [MenuItem("Scenes/Open Scene Catalog", false, 2000)]
        private static void OpenCatalog()
        {
            SceneCatalogWindow.Open();
        }

        private static UndoPropertyModification[] OnModified(UndoPropertyModification[] changes)
        {
            for (int index = 0; index < changes.Length; index++)
            {
                UnityEngine.Object target = changes[index].currentValue.target;
                if (target is SceneCatalog || target is GameScene)
                {
                    QueueRefresh();
                    break;
                }
            }

            return changes;
        }

        private static void QueueRefresh()
        {
            EditorApplication.delayCall -= Refresh;
            EditorApplication.delayCall += Refresh;
        }

        private static void Refresh()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                QueueRefresh();
                return;
            }

            foreach (string path in RegisteredPaths)
            {
                RemoveItem(path);
            }

            RegisteredPaths.Clear();
            SceneCatalog catalog = SceneCatalogEditorUtility.FindDefaultCatalog();
            if (catalog == null)
            {
                return;
            }

            for (int index = 0; index < catalog.Scenes.Count; index++)
            {
                GameScene scene = catalog.Scenes[index];
                if (scene == null)
                {
                    continue;
                }

                string path = GetUniqueMenuPath(scene.name, RegisteredPaths);

                AddItem(path, string.Empty, false, 100 + index,
                    () => OpenScene(catalog, scene),
                    () => !IsBusy() && catalog != null && scene != null);
                RegisteredPaths.Add(path);
            }
        }

        internal static string GetUniqueMenuPath(string name, ICollection<string> existing)
        {
            string prefix = "Scenes/" + name.Replace('/', ' ').Replace('\\', ' ');
            string path = prefix;
            int suffix = 2;
            while (existing.Contains(path) || path == "Scenes/Play or Stop" ||
                   path == "Scenes/Open Scene Catalog")
            {
                path = prefix + " (" + suffix++ + ")";
            }
            return path;
        }

        private static bool IsBusy() => EditorApplication.isPlayingOrWillChangePlaymode ||
            EditorApplication.isCompiling || EditorApplication.isUpdating;

        private static void OpenScene(SceneCatalog catalog, GameScene scene)
        {
            if (IsBusy() || catalog == null || scene == null ||
                SceneCatalogEditorUtility.FindDefaultCatalog() != catalog)
            {
                return;
            }

            bool found = false;
            foreach (GameScene candidate in catalog.Scenes)
            {
                found |= candidate == scene;
            }

            if (!found || !SceneCatalogEditorUtility.TryResolveScene(scene,
                    out SceneAsset _, out string path, out string _, out string error))
            {
                Debug.LogWarning("Scene selection changed or no longer resolves. Reopen the Scenes menu.");
                QueueRefresh();
                return;
            }

            var snapshot = new EditorUiSelectionSnapshot(catalog, scene);
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() || !snapshot.IsCurrent())
            {
                return;
            }

            if (SceneCatalogEditorUtility.FindDefaultCatalog() != catalog ||
                !SceneCatalogEditorUtility.TryResolveScene(scene,
                    out SceneAsset _, out string currentPath, out string _, out string _) || path != currentPath)
            {
                return;
            }

            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
    }
}
