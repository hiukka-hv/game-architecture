using System;
using Game.Bootstrap;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent.ApplicationUi
{
    /// <summary>Mounts the application UI prefab that the game's or the shell's <see cref="ApplicationUiConfig"/> names.</summary>
    [AddComponentMenu("Game/Persistent Services/Application UI Mount")]
    [DisallowMultipleComponent]
    public sealed class ApplicationUiMount : UnitySceneContentMount
    {
        [SerializeField]
        private ApplicationUiConfig config;

        protected override GameObject SelectPrefab(IServiceProvider applicationServices)
        {
            ApplicationUiConfig resolved = GameConfigOverrides.From(applicationServices).Resolve(config);
            if (resolved == null)
            {
                throw new InvalidOperationException($"Application UI mount '{name}' has no config.");
            }

            resolved.Validate();
            return resolved.Prefab;
        }
    }
}
