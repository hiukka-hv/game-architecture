using System;
using System.Collections.Generic;
using Game.Configuration;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Checks the runtime config a build ships. An invalid config stops the build.
    /// A Sandbox or other non-Production config is fine for test builds; for an
    /// Android App Bundle (the store upload) it logs an error but lets the build
    /// finish, because Sandbox keeps a separate guest save environment and
    /// switching later would present players with an empty profile.
    /// </summary>
    public sealed class GameRuntimeConfigBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            IReadOnlyList<GameRuntimeConfig> configs = FindShippedConfigs();
            string error = FindInvalidConfig(configs);
            if (!string.IsNullOrEmpty(error))
            {
                throw new BuildFailedException(error);
            }

            bool isAppBundle = report.summary.platform == BuildTarget.Android &&
                               EditorUserBuildSettings.buildAppBundle;
            string warning = FindStoreWarning(configs, isAppBundle);
            if (!string.IsNullOrEmpty(warning))
            {
                Debug.LogError(warning);
            }
        }

        internal static string FindInvalidConfig(IReadOnlyList<GameRuntimeConfig> configs)
        {
            if (configs == null)
            {
                throw new ArgumentNullException(nameof(configs));
            }

            for (int index = 0; index < configs.Count; index++)
            {
                try
                {
                    configs[index].CreateOptions();
                }
                catch (InvalidOperationException exception)
                {
                    return $"Game runtime config '{configs[index].name}' is invalid: " +
                           exception.Message;
                }
            }

            return string.Empty;
        }

        internal static string FindStoreWarning(IReadOnlyList<GameRuntimeConfig> configs, bool isAppBundle)
        {
            if (configs == null)
            {
                throw new ArgumentNullException(nameof(configs));
            }

            if (!isAppBundle)
            {
                return string.Empty;
            }

            for (int index = 0; index < configs.Count; index++)
            {
                GameRuntimeMode mode = configs[index].CreateOptions().Mode;
                if (mode != GameRuntimeMode.Production)
                {
                    return $"Game runtime config '{configs[index].name}' uses {mode} mode in an App Bundle. " +
                           "The build continues, but do not upload it: the store build must use Production " +
                           "because the mode selects the guest save environment.";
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
