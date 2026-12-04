using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// The list of scenes available to the project.
    /// </summary>
    [CreateAssetMenu(
        fileName = "SceneCatalog",
        menuName = "Unity Architect/Scene/Scene Catalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        [SerializeField]
        private GameScene[] scenes =
            Array.Empty<GameScene>();

        public IReadOnlyList<GameScene> Scenes => scenes;

        /// <summary>An unsaved copy that also lists the added scenes; this asset is left unchanged.</summary>
        public SceneCatalog CreateExtended(IReadOnlyList<GameScene> additions)
        {
            if (additions == null)
            {
                throw new ArgumentNullException(nameof(additions));
            }

            var combined = new List<GameScene>(scenes ?? Array.Empty<GameScene>());
            combined.AddRange(additions);
            SceneCatalog extended = Instantiate(this);
            extended.name = name;
            extended.hideFlags = HideFlags.DontSave;
            extended.scenes = combined.ToArray();
            extended.Validate();
            return extended;
        }

        public SceneRegistry CreateRegistry()
        {
            Validate();

            SceneRegistry registry =
                new SceneRegistry();

            for (int index = 0;
                 index < scenes.Length;
                 index++)
            {
                registry.Add(scenes[index].CreateDefinition());
            }

            return registry;
        }

        public void Validate()
        {
            if (scenes == null || scenes.Length == 0)
            {
                throw new InvalidOperationException("Scene catalog must contain at least one scene.");
            }

            HashSet<string> ids =
                new HashSet<string>(StringComparer.Ordinal);

            HashSet<string> addresses =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0;
                 index < scenes.Length;
                 index++)
            {
                GameScene scene = scenes[index];

                if (scene == null)
                {
                    throw new InvalidOperationException(
                        $"Scene catalog contains a null entry at index {index}.");
                }

                scene.Validate();

                if (!ids.Add(scene.Id))
                {
                    throw new InvalidOperationException(
                        $"Scene catalog contains duplicate id '{scene.Id}'.");
                }

                if (!addresses.Add(scene.Address))
                {
                    throw new InvalidOperationException(
                        $"Scene catalog contains duplicate address " +
                        $"'{scene.Address}'.");
                }
            }
        }
    }
}
