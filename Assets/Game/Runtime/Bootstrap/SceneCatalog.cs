using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Bootstrap
{
    [CreateAssetMenu(
        fileName = "SceneCatalog",
        menuName = "Unity Architect/Scene/Scene Catalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        [SerializeField]
        private GameScene[] scenes =
            Array.Empty<GameScene>();

        public IReadOnlyList<GameScene> Scenes => scenes;

        public SceneRegistry CreateRegistry()
        {
            Validate();

            SceneRegistry registry =
                new SceneRegistry();

            for (int index = 0;
                 index < scenes.Length;
                 index++)
            {
                registry.Add(
                    scenes[index].CreateDefinition());
            }

            return registry;
        }

        public void Validate()
        {
            if (scenes == null || scenes.Length == 0)
            {
                throw new InvalidOperationException(
                    "Scene catalog must contain at least one scene.");
            }

            HashSet<string> ids =
                new HashSet<string>(
                    StringComparer.Ordinal);

            HashSet<string> addresses =
                new HashSet<string>(
                    StringComparer.Ordinal);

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
