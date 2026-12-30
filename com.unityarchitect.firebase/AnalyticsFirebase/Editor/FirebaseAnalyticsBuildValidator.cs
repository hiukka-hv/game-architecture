using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Analytics.Firebase.Tests")]

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal sealed class FirebaseAnalyticsBuildValidator :
        IPreprocessBuildWithReport
    {
        private const string AndroidConfig =
            "Assets/google-services.json";
        private const string IosConfig =
            "Assets/GoogleService-Info.plist";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!IsProviderConfigured())
            {
                return;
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

        internal static bool IsProviderConfigured()
        {
            return AssetDatabase.FindAssets(
                    "t:FirebaseAnalyticsProviderFactoryAsset")
                .Length > 0;
        }

        internal static bool CollectsFromFirstLaunch()
        {
            AnalyticsConfig[] configs = AssetDatabase.FindAssets("t:" + nameof(AnalyticsConfig))
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<AnalyticsConfig>)
                .ToArray();
            string[] waiting = configs.Where(config => !CollectsFromFirstLaunch(config))
                .Select(AssetDatabase.GetAssetPath).ToArray();
            if (waiting.Length > 0 && waiting.Length < configs.Length)
            {
                Debug.LogWarning("Firebase Analytics starts off in this build, so first_open waits for the runtime: " +
                    $"these AnalyticsConfig assets do not collect from the first launch: {string.Join(", ", waiting)}.");
            }

            return CollectsFromFirstLaunch(configs);
        }

        internal static bool CollectsFromFirstLaunch(IReadOnlyCollection<AnalyticsConfig> configs)
        {
            return configs.Count > 0 && configs.All(CollectsFromFirstLaunch);
        }

        private static bool CollectsFromFirstLaunch(AnalyticsConfig config)
        {
            return config.CollectionEnabled && config.ConsentMode == AnalyticsConsentMode.NeverAsk;
        }

        private static void RequireFile(string path, string label)
        {
            if (!File.Exists(path))
            {
                throw new BuildFailedException(
                    $"{label} is missing at '{path}'. Download the file " +
                    "from the Firebase Console for this application.");
            }
        }
    }
}
