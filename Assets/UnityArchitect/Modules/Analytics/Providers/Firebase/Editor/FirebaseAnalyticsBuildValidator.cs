using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal sealed class FirebaseAnalyticsBuildValidator :
        IPreprocessBuildWithReport
    {
        private const string AndroidConfig =
            "Assets/google-services.json";
        private const string IosConfig =
            "Assets/GoogleService-Info.plist";
        private const string AndroidManifest =
            "Assets/Plugins/Android/AndroidManifest.xml";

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
                    ValidateAndroidFailClosedManifest();
                    break;
                case BuildTarget.iOS:
                    RequireFile(IosConfig, "Firebase iOS config");
                    break;
            }
        }

        private static bool IsProviderConfigured()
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

        private static void ValidateAndroidFailClosedManifest()
        {
            RequireFile(
                AndroidManifest,
                "Firebase Analytics fail-closed Android manifest");
            string content = File.ReadAllText(AndroidManifest);

            RequireFalseMetadata(
                content,
                "firebase_analytics_collection_enabled");
            RequireFalseMetadata(
                content,
                "google_analytics_adid_collection_enabled");
            RequireFalseMetadata(
                content,
                "google_analytics_default_allow_ad_personalization_signals");
        }

        private static void RequireFalseMetadata(
            string manifest,
            string key)
        {
            int keyIndex = manifest.IndexOf(
                $"android:name=\"{key}\"",
                StringComparison.Ordinal);

            if (keyIndex < 0)
            {
                throw new BuildFailedException(
                    $"Android manifest must declare '{key}' as false " +
                    "before Firebase startup.");
            }

            int elementEnd = manifest.IndexOf('>', keyIndex);
            string element = elementEnd < 0
                ? manifest.Substring(keyIndex)
                : manifest.Substring(keyIndex, elementEnd - keyIndex + 1);

            if (element.IndexOf(
                    "android:value=\"false\"",
                    StringComparison.OrdinalIgnoreCase) < 0)
            {
                throw new BuildFailedException(
                    $"Android manifest metadata '{key}' must be false.");
            }
        }
    }
}
