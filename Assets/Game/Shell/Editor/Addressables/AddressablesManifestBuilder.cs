using System;
using System.Collections.Generic;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Writes each owner's <see cref="AddressablesManifest"/> from what is registered today, so a project that
    /// registered its assets by hand adopts the manifests without changing a group. An asset outside every
    /// <c>Assets/Game/&lt;Owner&gt;</c> folder goes to the fallback owner's manifest.
    /// </summary>
    public static class AddressablesManifestBuilder
    {
        private const string FallbackOwner = "Shell";

        [MenuItem("Tools/Unity Architect/Create Addressables Manifests From Groups")]
        public static void CreateFromMenu()
        {
            IReadOnlyList<string> written = CreateFromGroups();
            Debug.Log("Addressables manifests written:\n" + string.Join("\n", written));
        }

        public static IReadOnlyList<string> CreateFromGroups()
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings
                ?? throw new InvalidOperationException("The project has no Addressables settings.");
            var byOwner = new SortedDictionary<string, List<AddressablesManifest.Entry>>(StringComparer.Ordinal);
            foreach (AddressableAssetGroup group in settings.groups.Where(value => value != null))
            {
                foreach (AddressableAssetEntry entry in group.entries.OrderBy(value => value.AssetPath))
                {
                    UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(entry.AssetPath);
                    if (asset == null)
                    {
                        continue;
                    }

                    string owner = GameFeatureProjects.ProjectOf(entry.AssetPath) ?? FallbackOwner;
                    if (!byOwner.TryGetValue(owner, out List<AddressablesManifest.Entry> entries))
                    {
                        entries = new List<AddressablesManifest.Entry>();
                        byOwner.Add(owner, entries);
                    }

                    entries.Add(new AddressablesManifest.Entry(asset, group.Name));
                }
            }

            var written = new List<string>();
            foreach (KeyValuePair<string, List<AddressablesManifest.Entry>> owner in byOwner)
            {
                string path = $"Assets/Game/{owner.Key}/Editor/{owner.Key}AddressablesManifest.asset";
                AddressablesManifest manifest = AssetDatabase.LoadAssetAtPath<AddressablesManifest>(path);
                if (manifest == null)
                {
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    manifest = ScriptableObject.CreateInstance<AddressablesManifest>();
                    AssetDatabase.CreateAsset(manifest, path);
                }

                manifest.Replace(owner.Value);
                EditorUtility.SetDirty(manifest);
                written.Add($"{path} ({owner.Value.Count})");
            }

            AssetDatabase.SaveAssets();
            return written;
        }
    }
}
