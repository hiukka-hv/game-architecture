using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityArchitect.Platforms.Unity.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.Editor
{
    internal sealed class FirebaseRemoteConfigBuildValidator :
        IPreprocessBuildWithReport
    {
        private const string AndroidConfig =
            "Assets/google-services.json";
        private const string IosConfig =
            "Assets/GoogleService-Info.plist";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            IReadOnlyList<RemoteConfigConfig> configs =
                FindConfiguredRemoteConfigs();
            if (configs.Count == 0)
            {
                return;
            }

            for (int index = 0; index < configs.Count; index++)
            {
                configs[index].Validate();
            }

            switch (report.summary.platform)
            {
                case BuildTarget.Android:
                    RequireFile(AndroidConfig, "Firebase Android config");
                    break;
                case BuildTarget.iOS:
                    RequireFile(IosConfig, "Firebase iOS config");
                    break;
            }
        }

        private static IReadOnlyList<RemoteConfigConfig>
            FindConfiguredRemoteConfigs()
        {
            string[] guids = AssetDatabase.FindAssets(
                "t:RemoteConfigConfig");
            var configs = new List<RemoteConfigConfig>();

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                RemoteConfigConfig config =
                    AssetDatabase.LoadAssetAtPath<RemoteConfigConfig>(path);
                if (config?.Source is FirebaseRemoteConfigSourceAsset)
                {
                    configs.Add(config);
                }
            }

            return configs;
        }

        private static void RequireFile(string path, string label)
        {
            if (!File.Exists(path))
            {
                throw new BuildFailedException(
                    $"{label} is missing at '{path}'. Download it from " +
                    "the Firebase Console for this application.");
            }
        }
    }
}
