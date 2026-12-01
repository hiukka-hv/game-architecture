using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Xml;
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
            ValidateFailClosedManifest(File.ReadAllText(AndroidManifest));
        }

        internal static void ValidateFailClosedManifest(string manifest)
        {
            var document = new XmlDocument { XmlResolver = null };
            try
            {
                document.LoadXml(manifest);
            }
            catch (XmlException exception)
            {
                throw new BuildFailedException($"Invalid Android manifest XML: {exception.Message}");
            }

            var namespaces = new XmlNamespaceManager(document.NameTable);
            namespaces.AddNamespace("android", "http://schemas.android.com/apk/res/android");
            RequireFalseMetadata(document, namespaces, "firebase_analytics_collection_enabled");
            RequireFalseMetadata(document, namespaces, "google_analytics_adid_collection_enabled");
            RequireFalseMetadata(document, namespaces, "google_analytics_default_allow_ad_personalization_signals");
        }

        private static void RequireFalseMetadata(XmlDocument manifest, XmlNamespaceManager namespaces, string key)
        {
            XmlNodeList nodes = manifest.SelectNodes($"/manifest/application/meta-data[@android:name='{key}']", namespaces);
            if (nodes == null || nodes.Count != 1 || nodes[0].SelectSingleNode("@android:value", namespaces)?.Value != "false")
            {
                throw new BuildFailedException($"Android manifest must declare exactly one application metadata '{key}' with value false.");
            }
        }
    }
}
