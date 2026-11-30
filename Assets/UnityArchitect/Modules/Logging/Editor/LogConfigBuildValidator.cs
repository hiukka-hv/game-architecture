using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Systems.Logging;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Logging.Editor
{
    internal sealed class LogConfigBuildValidator :
        IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(
            BuildReport report)
        {
            if (EditorUserBuildSettings.development)
            {
                return;
            }

            string[] configGuids =
                AssetDatabase.FindAssets("t:LogConfig");

            for (int index = 0;
                 index < configGuids.Length;
                 index++)
            {
                string path =
                    AssetDatabase.GUIDToAssetPath(
                        configGuids[index]);
                LogConfig config =
                    AssetDatabase.LoadAssetAtPath<LogConfig>(
                        path);

                if (config == null ||
                    (int)config.ReleaseMinimumLevel >= (int)LogLevel.Information ||
                    !config.HasEnabledLevelBelow(
                        LogLevel.Information))
                {
                    continue;
                }

                Debug.LogWarning(
                    $"[Unity Architect][Logging] Non-development build uses " +
                    $"'{path}' with a release minimum level below Information and verbose levels enabled. " +
                    "Raise Release Minimum Level unless this output is intentionally required.",
                    config);
            }
        }
    }
}
