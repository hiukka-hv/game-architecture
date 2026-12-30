using System;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    /// <summary>
    /// Writes Firebase's start-up defaults into the generated Android manifest, so a game keeps Unity's own manifest
    /// and needs no custom one. Collection and analytics storage start on when the game collects from the first
    /// launch, and off when it asks for consent first; every advertising default starts off. A custom manifest Unity
    /// made from its template lists both Unity activities as launchers; the generated copy keeps only the one Player
    /// Settings > Application Entry picks, so the app shows one icon. The file under Assets is never changed.
    /// </summary>
    internal sealed class FirebaseAnalyticsAndroidManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";
        internal const string UnityActivity = "com.unity3d.player.UnityPlayerActivity";
        internal const string UnityGameActivity = "com.unity3d.player.UnityPlayerGameActivity";

        internal static readonly string[] CollectionKeys =
        {
            "firebase_analytics_collection_enabled",
            "google_analytics_default_allow_analytics_storage"
        };

        internal static readonly string[] AdvertisingKeys =
        {
            "google_analytics_adid_collection_enabled",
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
            AndroidApplicationEntry entry = PlayerSettings.Android.applicationEntry;
            Apply(document, (entry & AndroidApplicationEntry.Activity) != 0,
                (entry & AndroidApplicationEntry.GameActivity) != 0,
                FirebaseAnalyticsBuildValidator.CollectsFromFirstLaunch());
            document.Save(manifestPath);
        }

        /// <summary>
        /// Keeps the launcher of the chosen application entry, checks one launcher is left and sets every default;
        /// running it twice changes nothing.
        /// </summary>
        internal static void Apply(XmlDocument document, bool activityEntry, bool gameActivityEntry,
            bool collectsFromFirstLaunch)
        {
            var namespaces = new XmlNamespaceManager(document.NameTable);
            namespaces.AddNamespace("android", AndroidNamespace);
            XmlElement application = document.SelectSingleNode("/manifest/application") as XmlElement
                ?? throw new BuildFailedException("The generated Android manifest has no application element.");

            DropUnusedUnityLauncher(application, namespaces, activityEntry, gameActivityEntry);
            RequireSingleLauncher(application, namespaces);
            foreach (string key in CollectionKeys)
            {
                SetValue(document, application, namespaces, key, collectsFromFirstLaunch);
            }

            foreach (string key in AdvertisingKeys)
            {
                SetValue(document, application, namespaces, key, false);
            }
        }

        /// <summary>
        /// Removes the Unity activity the application entry does not use, when both are launchers. Other activities,
        /// and a manifest with one launcher, are left as they are.
        /// </summary>
        private static void DropUnusedUnityLauncher(XmlElement application, XmlNamespaceManager namespaces,
            bool activityEntry, bool gameActivityEntry)
        {
            if (activityEntry == gameActivityEntry)
            {
                return;
            }

            string unused = activityEntry ? UnityGameActivity : UnityActivity;
            string kept = activityEntry ? UnityActivity : UnityGameActivity;
            if (FindLauncher(application, namespaces, kept) != null &&
                FindLauncher(application, namespaces, unused) is XmlNode drop)
            {
                application.RemoveChild(drop);
            }
        }

        private static XmlNode FindLauncher(XmlElement application, XmlNamespaceManager namespaces, string activity)
        {
            return application.SelectSingleNode($"activity[@android:name='{activity}']" +
                "[intent-filter/category/@android:name='android.intent.category.LAUNCHER']", namespaces);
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
                    "shows no icon (0) or several (2+). Pick one Player Settings > Application Entry, or keep one " +
                    "launcher activity in Assets/Plugins/Android/AndroidManifest.xml.");
            }
        }

        private static void SetValue(XmlDocument document, XmlElement application, XmlNamespaceManager namespaces,
            string key, bool value)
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
            metadata.SetAttribute("value", AndroidNamespace, value ? "true" : "false");
            application.AppendChild(metadata);
        }
    }
}
