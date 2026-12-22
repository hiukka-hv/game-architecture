using System;
using Game.Bootstrap;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Gameplay
{
    /// <summary>Mounts the gameplay screen that the game's or the template's <see cref="GameplayScreenConfig"/> names.</summary>
    [AddComponentMenu("Game/Gameplay/Gameplay Screen Mount")]
    [DisallowMultipleComponent]
    public sealed class GameplayScreenMount : UnitySceneContentMount
    {
        [SerializeField]
        private GameplayScreenConfig config;

        protected override GameObject SelectPrefab(IServiceProvider applicationServices)
        {
            GameplayScreenConfig resolved = GameConfigOverrides.From(applicationServices).Resolve(config);
            if (resolved == null)
            {
                throw new InvalidOperationException($"Gameplay screen mount '{name}' has no config.");
            }

            resolved.Validate();
            return resolved.Prefab;
        }
    }
}
