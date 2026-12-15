using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    /// <summary>
    /// Project-wide IAP asset rules for the editor tools: a project's own configuration and catalog replace the
    /// samples a read-only package ships, and a renamed product keeps every saved reference to it. Editor main
    /// thread only; holds no state.
    /// </summary>
    internal static class IAPProjectAssets
    {
        private const string ReferenceType = nameof(IAPProductReference);
        private const string ReferenceField = ".productId";

        /// <summary>Drops package samples from the list when the project has an asset of its own.</summary>
        public static void DropPackageSamples<T>(List<T> assets) where T : Object =>
            DropPackageSamples(assets, IsReadOnlyPackageAsset);

        internal static void DropPackageSamples<T>(List<T> assets, Func<Object, bool> isPackageSample)
            where T : Object
        {
            if (assets.Exists(asset => !isPackageSample(asset)))
            {
                assets.RemoveAll(asset => isPackageSample(asset));
            }
        }

        /// <summary>
        /// Points every saved product reference under Assets from one id to another; returns how many changed.
        /// </summary>
        public static int RenameProductReferences(string oldId, string newId)
        {
            if (string.IsNullOrWhiteSpace(oldId) || string.Equals(oldId, newId, StringComparison.Ordinal))
            {
                return 0;
            }

            int renamed = 0;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" }))
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            foreach (string path in paths)
            {
                // Assets are saved as text, so only files that store a reference to the id are loaded.
                if (!File.Exists(path) || !File.ReadAllText(path).Contains("productId: " + oldId))
                {
                    continue;
                }

                foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    renamed += asset == null ? 0 : Rename(asset, oldId, newId);
                }
            }

            return renamed;
        }

        private static int Rename(Object asset, string oldId, string newId)
        {
            int renamed = 0;
            using (var serialized = new SerializedObject(asset))
            {
                SerializedProperty property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType == SerializedPropertyType.String &&
                        property.stringValue == oldId &&
                        property.propertyPath.EndsWith(ReferenceField, StringComparison.Ordinal) &&
                        IsReference(serialized, property.propertyPath))
                    {
                        property.stringValue = newId;
                        renamed++;
                    }
                }

                if (renamed > 0)
                {
                    serialized.ApplyModifiedProperties();
                    EditorUtility.SetDirty(asset);
                }
            }

            return renamed;
        }

        private static bool IsReference(SerializedObject serialized, string fieldPath)
        {
            string parentPath = fieldPath.Substring(0, fieldPath.Length - ReferenceField.Length);
            return serialized.FindProperty(parentPath)?.type == ReferenceType;
        }

        private static bool IsReadOnlyPackageAsset(Object asset)
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(asset));
            return package != null &&
                   package.source != PackageSource.Embedded &&
                   package.source != PackageSource.Local;
        }
    }
}
