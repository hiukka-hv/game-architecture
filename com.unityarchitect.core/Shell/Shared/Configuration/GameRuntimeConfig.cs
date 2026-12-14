using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Logging;

namespace Game.Configuration
{
    [CreateAssetMenu(fileName = "GameRuntimeConfig", menuName = "Game/Runtime Config")]
    public sealed class GameRuntimeConfig : ScriptableObject
    {
        [Tooltip("Production disables all Sandbox options, including in the Editor. " +
                 "This does not change Unity's Development Build setting or provider environments.")]
        [SerializeField]
        private GameRuntimeMode mode = GameRuntimeMode.Production;

        [SerializeField]
        private SandboxOptions sandboxOptions = new SandboxOptions();

        [Tooltip("Optional. Assign an asset to customize logging in either mode; leave empty to use Logging defaults.")]
        [SerializeField]
        private LogConfig logConfig;

        public LogConfig LogConfig => logConfig;

        public GameRuntimeOptions CreateOptions()
        {
            if (sandboxOptions == null)
            {
                throw new InvalidOperationException("Game runtime Sandbox options are missing.");
            }

            return new GameRuntimeOptions(
                mode,
                sandboxOptions.EnableDebug,
                sandboxOptions.EnableDiagnostics);
        }

        [Serializable]
        private sealed class SandboxOptions
        {
            [Tooltip("Allows game-specific debug features when their consumers are implemented. " +
                     "Independent of Diagnostics and LogConfig; ignored in Production.")]
            [SerializeField]
            private bool enableDebug;

            [Tooltip("Enables the Diagnostics UI, FPS launcher and its QA actions in Sandbox. " +
                     "Ignored in Production, even when Unity is a Development Build.")]
            [SerializeField]
            private bool enableDiagnostics;

            public bool EnableDebug => enableDebug;
            public bool EnableDiagnostics => enableDiagnostics;
        }
    }
}
