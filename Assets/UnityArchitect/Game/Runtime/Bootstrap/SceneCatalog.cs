using System;
using System.Collections.Generic;
using Game.Flow;
using UnityEngine;
using UnityArchitect.Systems.Scene;

namespace Game.Bootstrap
{
    public enum GameSceneRole
    {
        None = 0,
        Splash = 1,
        Loading = 2,
        Menu = 3,
        Persistent = 4
    }

    [Serializable]
    public sealed class SceneCatalogEntry
    {
        [SerializeField]
        private string id;

        [SerializeField]
        private string address;

        [SerializeField]
        private bool persistent;

        [SerializeField]
        private GameSceneRole role;

        public string Id => id;
        public string Address => address;
        public bool Persistent => persistent;
        public GameSceneRole Role => role;

        public SceneDefinition CreateDefinition()
        {
            Validate();

            return new SceneDefinition(
                id,
                address,
                persistent);
        }

        public void Validate()
        {
            ValidateValue(id, nameof(id));
            ValidateValue(address, nameof(address));
        }

        private static void ValidateValue(
            string value,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Scene catalog field '{fieldName}' is not configured.");
            }

            if (!string.Equals(
                    value,
                    value.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Scene catalog field '{fieldName}' cannot contain " +
                    "leading or trailing whitespace.");
            }
        }
    }

    [CreateAssetMenu(
        fileName = "SceneCatalog",
        menuName = "Unity Architect/Scene/Scene Catalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        [SerializeField]
        private SceneCatalogEntry[] scenes =
            Array.Empty<SceneCatalogEntry>();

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

        public GameSceneMap CreateGameSceneMap()
        {
            Validate();

            return new GameSceneMap(
                GetRequiredSceneId(GameSceneRole.Splash),
                GetRequiredSceneId(GameSceneRole.Loading),
                GetRequiredSceneId(GameSceneRole.Menu),
                GetRequiredSceneId(GameSceneRole.Persistent));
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

            HashSet<GameSceneRole> roles =
                new HashSet<GameSceneRole>();

            for (int index = 0;
                 index < scenes.Length;
                 index++)
            {
                SceneCatalogEntry scene = scenes[index];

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

                if (scene.Role != GameSceneRole.None &&
                    !roles.Add(scene.Role))
                {
                    throw new InvalidOperationException(
                        $"Scene catalog contains more than one scene with role " +
                        $"'{scene.Role}'.");
                }

                if (scene.Role == GameSceneRole.Persistent &&
                    !scene.Persistent)
                {
                    throw new InvalidOperationException(
                        $"Scene '{scene.Id}' has the Persistent role but is not " +
                        "marked persistent.");
                }
            }

            ValidateRequiredRole(roles, GameSceneRole.Splash);
            ValidateRequiredRole(roles, GameSceneRole.Loading);
            ValidateRequiredRole(roles, GameSceneRole.Menu);
            ValidateRequiredRole(roles, GameSceneRole.Persistent);
        }

        private string GetRequiredSceneId(
            GameSceneRole role)
        {
            for (int index = 0;
                 index < scenes.Length;
                 index++)
            {
                if (scenes[index].Role == role)
                {
                    return scenes[index].Id;
                }
            }

            throw new InvalidOperationException(
                $"Scene catalog does not define the required role '{role}'.");
        }

        private static void ValidateRequiredRole(
            HashSet<GameSceneRole> roles,
            GameSceneRole role)
        {
            if (!roles.Contains(role))
            {
                throw new InvalidOperationException(
                    $"Scene catalog does not define the required role '{role}'.");
            }
        }
    }
}
