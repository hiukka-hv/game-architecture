using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Splash
{
    /// <summary>
    /// Mounts the splash screen prefab that the game's <see cref="SplashConfig"/> names, or the shell's one.
    /// </summary>
    [AddComponentMenu("Game/Splash/Splash Screen Mount")]
    [DisallowMultipleComponent]
    public sealed class SplashScreenMount : UnitySceneContentMount
    {
        [Tooltip("Shown when the SplashConfig in use names no screen prefab.")]
        [SerializeField]
        private GameObject defaultPrefab;

        protected override GameObject SelectPrefab(IServiceProvider applicationServices)
        {
            SplashConfig config = applicationServices.GetService<SplashConfig>();
            return config != null && config.ScreenPrefab != null
                ? config.ScreenPrefab
                : defaultPrefab;
        }
    }
}
