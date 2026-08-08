using System;
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Callbacks;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor
{
    internal static class FirebaseAnalyticsIosPostprocessor
    {
        private const string CollectionKey =
            "FIREBASE_ANALYTICS_COLLECTION_ENABLED";

        [PostProcessBuild(1000)]
        private static void OnPostprocessBuild(
            BuildTarget target,
            string pathToBuiltProject)
        {
            if (target != BuildTarget.iOS ||
                AssetDatabase.FindAssets(
                        "t:FirebaseAnalyticsProviderFactoryAsset")
                    .Length == 0)
            {
                return;
            }

            string plistPath = Path.Combine(
                pathToBuiltProject,
                "Info.plist");
            var document = new XmlDocument
            {
                PreserveWhitespace = true
            };
            document.Load(plistPath);
            XmlNode dictionary = document.SelectSingleNode("/plist/dict")
                ?? throw new InvalidOperationException(
                    "Generated iOS Info.plist has no root dictionary.");
            XmlNode existingKey = FindKey(dictionary, CollectionKey);

            if (existingKey != null)
            {
                XmlNode existingValue = NextElement(existingKey);

                if (existingValue != null)
                {
                    dictionary.RemoveChild(existingValue);
                }

                dictionary.RemoveChild(existingKey);
            }

            XmlElement key = document.CreateElement("key");
            key.InnerText = CollectionKey;
            XmlElement disabled = document.CreateElement("false");
            dictionary.AppendChild(key);
            dictionary.AppendChild(disabled);
            document.Save(plistPath);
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
