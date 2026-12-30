using System;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Callbacks;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal static class FirebaseAnalyticsIosPostprocessor
    {
        internal static readonly string[] CollectionKeys =
        {
            "FIREBASE_ANALYTICS_COLLECTION_ENABLED",
            "GOOGLE_ANALYTICS_DEFAULT_ALLOW_ANALYTICS_STORAGE"
        };

        internal static readonly string[] AdvertisingKeys =
        {
            "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_STORAGE",
            "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_USER_DATA",
            "GOOGLE_ANALYTICS_DEFAULT_ALLOW_AD_PERSONALIZATION_SIGNALS"
        };

        [PostProcessBuild(1000)]
        private static void OnPostprocessBuild(
            BuildTarget target,
            string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS || !FirebaseAnalyticsBuildValidator.IsProviderConfigured())
            {
                return;
            }

            string plistPath = Path.Combine(
                pathToBuiltProject,
                "Info.plist");
            var document = new XmlDocument
            {
                PreserveWhitespace = true,
                XmlResolver = null
            };
            document.Load(plistPath);
            Apply(document, FirebaseAnalyticsBuildValidator.CollectsFromFirstLaunch());
            document.Save(plistPath);
        }

        internal static void Apply(XmlDocument document, bool collectsFromFirstLaunch)
        {
            foreach (string key in CollectionKeys)
            {
                SetValue(document, key, collectsFromFirstLaunch);
            }

            foreach (string key in AdvertisingKeys)
            {
                SetValue(document, key, false);
            }
        }

        private static void SetValue(XmlDocument document, string keyName, bool value)
        {
            XmlNode dictionary = document.SelectSingleNode("/plist/dict")
                ?? throw new InvalidOperationException(
                    "Generated iOS Info.plist has no root dictionary.");
            XmlNode existingKey = FindKey(dictionary, keyName);

            while (existingKey != null)
            {
                XmlNode existingValue = NextElement(existingKey);
                if (existingValue == null || existingValue.Name == "key")
                {
                    throw new InvalidOperationException("Generated iOS Info.plist has a collection key without a value.");
                }

                dictionary.RemoveChild(existingValue);
                dictionary.RemoveChild(existingKey);
                existingKey = FindKey(dictionary, keyName);
            }

            XmlElement key = document.CreateElement("key");
            key.InnerText = keyName;
            dictionary.AppendChild(key);
            dictionary.AppendChild(document.CreateElement(value ? "true" : "false"));
        }

        private static XmlNode FindKey(XmlNode dictionary, string key)
        {
            for (XmlNode node = dictionary.FirstChild;
                 node != null;
                 node = node.NextSibling)
            {
                if (node.NodeType == XmlNodeType.Element &&
                    string.Equals(node.Name, "key", StringComparison.Ordinal) &&
                    string.Equals(
                        node.InnerText,
                        key,
                        StringComparison.Ordinal))
                {
                    return node;
                }
            }

            return null;
        }

        private static XmlNode NextElement(XmlNode node)
        {
            for (XmlNode candidate = node.NextSibling;
                 candidate != null;
                 candidate = candidate.NextSibling)
            {
                if (candidate.NodeType == XmlNodeType.Element)
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
