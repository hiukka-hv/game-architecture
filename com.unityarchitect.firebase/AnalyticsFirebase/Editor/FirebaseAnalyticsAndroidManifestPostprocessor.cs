using System;
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEditor.Build;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    /// <summary>
    /// Writes Firebase's fail-closed defaults into the generated Android manifest, so a game keeps Unity's own
    /// manifest and needs no custom one: collection and every Consent Mode default start off, and the runtime turns
    /// them on once collection is allowed. It also stops a build whose manifest has no single launcher activity.
    /// </summary>
    internal sealed class FirebaseAnalyticsAndroidManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

        internal static readonly string[] DisabledByDefault =
        {
            "firebase_analytics_collection_enabled",
            "google_analytics_adid_collection_enabled",
            "google_analytics_default_allow_analytics_storage",
            "google_analytics_default_allow_ad_storage",
            "google_analytics_default_allow_ad_user_data",
            "google_analytics_default_allow_ad_personalization_signals"
        };

        public int callbackOrder => 1000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (!FirebaseAnalyticsBuildValidator.IsProviderConfigured())
            {
                return;
            }

            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            document.Load(manifestPath);
            Apply(document);
            document.Save(manifestPath);
        }

        /// <summary>Checks the launcher activity and sets every default to false; running it twice changes nothing.</summary>
        internal static void Apply(XmlDocument document)
        {
            var namespaces = new XmlNamespaceManager(document.NameTable);
            namespaces.AddNamespace("android", AndroidNamespace);
            XmlElement application = document.SelectSingleNode("/manifest/application") as XmlElement
                ?? throw new BuildFailedException("The generated Android manifest has no application element.");

            RequireSingleLauncher(application, namespaces);
            foreach (string key in DisabledByDefault)
            {
                SetFalse(document, application, namespaces, key);
            }
        }

        private static void RequireSingleLauncher(XmlElement application, XmlNamespaceManager namespaces)
        {
            XmlNodeList launchers = application.SelectNodes(
                "activity[intent-filter/category/@android:name='android.intent.category.LAUNCHER']", namespaces);
            int count = launchers?.Count ?? 0;
            if (count != 1)
            {
                throw new BuildFailedException(
                    $"The Android manifest declares {count} launcher activities; it needs exactly one, or the app " +
                    "shows no icon (0) or several (2+). Remove Assets/Plugins/Android/AndroidManifest.xml to use " +
                    "Unity's own manifest, or keep only the activity that matches Player Settings > Application Entry.");
            }
        }

        private static void SetFalse(XmlDocument document, XmlElement application, XmlNamespaceManager namespaces,
            string key)
        {
            XmlNodeList existing = application.SelectNodes($"meta-data[@android:name='{key}']", namespaces);
            if (existing != null)
            {
                foreach (XmlNode node in existing)
                {
                    application.RemoveChild(node);
                }
            }

            XmlElement metadata = document.CreateElement("meta-data");
            metadata.SetAttribute("name", AndroidNamespace, key);
            metadata.SetAttribute("value", AndroidNamespace, "false");
            application.AppendChild(metadata);
        }
    }
}
