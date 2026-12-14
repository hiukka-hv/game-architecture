using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
#if UNITY_ARCHITECT_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
#endif

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>Addresses, type names and the list of assets nothing appears to use.</summary>
    internal static class AssetCatalogQueries
    {
        private static readonly string[] CodeExtensions = { ".cs", ".asmdef", ".asmref", ".dll", ".rsp", ".unity" };
        private static readonly string[] LoadedByPath =
            { "/Editor/", "/Resources/", "/StreamingAssets/", "/Plugins/", "Assets/AddressableAssetsData/" };

        /// <summary>Address by asset path; empty without the Addressables package.</summary>
        public static Dictionary<string, string> Addresses()
        {
            Dictionary<string, string> addresses = new Dictionary<string, string>(StringComparer.Ordinal);
#if UNITY_ARCHITECT_ADDRESSABLES
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return addresses;
            }

            List<AddressableAssetEntry> entries = new List<AddressableAssetEntry>();
            settings.GetAllAssets(entries, true);
            foreach (AddressableAssetEntry entry in entries)
            {
                addresses[entry.AssetPath] = entry.address;
            }
#endif
            return addresses;
        }

        public static string TypeName(string path)
        {
            Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
            return type == null ? "Unknown" : type.Name;
        }

        /// <summary>
        /// Assets no other asset references and that are not loaded by a known path. Code that loads by name or GUID at
        /// run time is invisible here, so the result is a list to review, never a list to delete.
        /// </summary>
        public static List<string> UnusedCandidates(AssetReferenceIndex index, ICollection<string> addressed)
        {
            return index.Assets
                .Where(path => index.UsedBy(path).Count == 0 && !addressed.Contains(path) && !IsReachableByPath(path) &&
                    !IsInAddressedFolder(path, addressed))
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static bool IsReachableByPath(string path)
        {
            return CodeExtensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) ||
                LoadedByPath.Any(segment => path.IndexOf(segment, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static bool IsInAddressedFolder(string path, ICollection<string> addressed)
        {
            for (int slash = path.LastIndexOf('/'); slash > 0; slash = path.LastIndexOf('/', slash - 1))
            {
                if (addressed.Contains(path.Substring(0, slash)))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
