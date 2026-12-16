using System;
using Game.Bootstrap;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Menu
{
    /// <summary>Mounts the menu screen that the game's or the shell's <see cref="MenuScreenConfig"/> names.</summary>
    [AddComponentMenu("Game/Menu/Menu Screen Mount")]
    [DisallowMultipleComponent]
    public sealed class MenuScreenMount : UnitySceneContentMount
    {
        [SerializeField]
        private MenuScreenConfig config;

        protected override GameObject SelectPrefab(IServiceProvider applicationServices)
        {
            MenuScreenConfig resolved = GameConfigOverrides.From(applicationServices).Resolve(config);
            if (resolved == null)
            {
                throw new InvalidOperationException($"Menu screen mount '{name}' has no config.");
            }

            resolved.Validate();
            return resolved.Prefab;
        }
    }
}
