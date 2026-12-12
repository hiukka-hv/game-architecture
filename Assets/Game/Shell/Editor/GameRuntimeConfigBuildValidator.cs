using System;
using System.Collections.Generic;
using Game.Configuration;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace Game.Editor
{
    /// <summary>
    /// Rejects a release build whose shipped runtime config is not Production.
    /// Sandbox keeps a separate guest save environment, so shipping it and
    /// switching later would present players with an empty profile.
    /// </summary>
    public sealed class GameRuntimeConfigBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            bool isDevelopmentBuild =
                (report.summary.options & BuildOptions.Development) != 0;
            string error = Validate(
                FindShippedConfigs(),
                isDevelopmentBuild);

            if (!string.IsNullOrEmpty(error))
            {
                throw new BuildFailedException(error);
            }
        }

        internal static string Validate(
            IReadOnlyList<GameRuntimeConfig> configs,
            bool isDevelopmentBuild)
        {
            if (configs == null)
            {
                throw new ArgumentNullException(nameof(configs));
            }

            if (isDevelopmentBuild)
            {
                return string.Empty;
            }

            for (int index = 0; index < configs.Count; index++)
            {
                GameRuntimeConfig config = configs[index];
                GameRuntimeMode mode;

                try
                {
                    mode = config.CreateOptions().Mode;
                }
                catch (InvalidOperationException exception)
                {
                    return $"Game runtime config '{config.name}' is invalid: " +
                           exception.Message;
                }

                if (mode != GameRuntimeMode.Production)
                {
                    return $"Game runtime config '{config.name}' uses {mode} mode. " +
                           "A release build must use Production because the mode " +
                           "selects the guest save environment. Switch the mode to " +
                           "Production, or enable Development Build for QA.";
                }
            }

            return string.Empty;
        }

        private static IReadOnlyList<GameRuntimeConfig> FindShippedConfigs()
        {
            List<string> scenePaths = new List<string>();

            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    scenePaths.Add(scene.path);
                }
            }

            List<GameRuntimeConfig> configs = new List<GameRuntimeConfig>();

            if (scenePaths.Count == 0)
            {
                return configs;
            }

            string[] dependencies =
                AssetDatabase.GetDependencies(scenePaths.ToArray(), true);

            foreach (string path in dependencies)
            {
                if (AssetDatabase.GetMainAssetTypeAtPath(path) !=
                    typeof(GameRuntimeConfig))
                {
                    continue;
                }

                GameRuntimeConfig config =
                    AssetDatabase.LoadAssetAtPath<GameRuntimeConfig>(path);

                if (config != null)
                {
                    configs.Add(config);
                }
            }

            return configs;
        }
    }
}
