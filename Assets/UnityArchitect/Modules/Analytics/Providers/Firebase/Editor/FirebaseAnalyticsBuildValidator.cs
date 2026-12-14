using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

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
