using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    public static partial class SceneCatalogEditorUtility
    {
        /// <summary>
        /// Scenes the project adds to its catalogs outside a SceneCatalog asset, read the way the running game reads
        /// them (a game adds its scenes through its feature set). The shell sets it; empty when nothing does.
        /// </summary>
        public static Func<IReadOnlyList<GameScene>> ProjectSceneSource { get; set; }

        /// <summary>The scenes the game runs with: the catalog's, then the project's own.</summary>
        public static IReadOnlyList<GameScene> GetProjectScenes(SceneCatalog catalog)
        {
            var scenes = new List<GameScene>();
            if (catalog != null)
            {
                scenes.AddRange(catalog.Scenes);
            }

            AddMissing(scenes, ReadProjectSource());
            return scenes;
        }

        internal static void AddMissing(List<GameScene> scenes, IReadOnlyList<GameScene> additions)
        {
            if (additions == null)
            {
                return;
            }

            foreach (GameScene scene in additions)
            {
                if (scene != null && !scenes.Contains(scene))
                {
                    scenes.Add(scene);
                }
            }
        }

        private static List<GameScene> GetAllProjectScenes()
        {
            var scenes = new List<GameScene>();
            foreach (string guid in AssetDatabase.FindAssets("t:SceneCatalog"))
            {
                SceneCatalog catalog = AssetDatabase.LoadAssetAtPath<SceneCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                if (catalog != null)
                {
                    AddMissing(scenes, catalog.Scenes);
                }
            }

            AddMissing(scenes, ReadProjectSource());
            return scenes;
        }

        // A broken feature set setup must not take the scene list or Play down with it.
        private static IReadOnlyList<GameScene> ReadProjectSource()
        {
            try
            {
                return ProjectSceneSource?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("The scene list shows the catalog only: the project's own scenes could not be read. " +
                                 exception.Message);
                return null;
            }
        }
    }
}
