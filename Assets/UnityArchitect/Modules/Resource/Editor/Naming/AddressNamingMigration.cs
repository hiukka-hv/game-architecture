using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    /// <summary>
    /// Moves a project to file-name addresses in one step: previews every address change, refuses while two assets
    /// would share an address, then renames the entries and rewrites serialized string fields (assets, prefabs,
    /// scenes) that held an old address. Code constants are not touched and are listed for review. Editor main
    /// thread only.
    /// </summary>
    public static class AddressNamingMigration
    {
        private static readonly string[] SerializedExtensions = { ".asset", ".prefab", ".unity" };

        [MenuItem("Tools/Unity Architect/Assets/Use File-Name Addresses...")]
        public static void Run()
        {
            AddressableAssetSettings settings = AddressNaming.ProjectSettings;
            if (settings == null)
            {
                EditorUtility.DisplayDialog("File-name addresses", "The project has no Addressables settings.", "OK");
                return;
            }

            IReadOnlyList<AddressRename> renames = AddressNaming.Plan(settings, AddressNamingSettings.instance.ManualLabel);
            IReadOnlyDictionary<string, IReadOnlyList<string>> duplicates = AddressNaming.Duplicates(settings, renames);
            Debug.Log(Describe(renames, duplicates));
            if (duplicates.Count > 0)
            {
                EditorUtility.DisplayDialog("File-name addresses",
                    $"{duplicates.Count} addresses would be shared by more than one asset (listed in the Console). " +
                    "Rename those files, or give one the manual-address label, then run this again.", "OK");
                return;
            }

            if (renames.Count == 0)
            {
                EditorUtility.DisplayDialog("File-name addresses", "Every address already matches its file name.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("File-name addresses",
                    $"Change {renames.Count} addresses to file names (listed in the Console) and update assets, " +
                    "prefabs and scenes that refer to the old addresses?", "Apply", "Cancel"))
            {
                return;
            }

            ApplyPlan(settings, renames);
        }

        /// <summary>
        /// The migration without dialogs, for <c>-executeMethod</c>: throws while addresses would be shared.
        /// </summary>
        public static void RunBatch()
        {
            AddressableAssetSettings settings = AddressNaming.ProjectSettings ??
                throw new InvalidOperationException("The project has no Addressables settings.");
            IReadOnlyList<AddressRename> renames = AddressNaming.Plan(settings, AddressNamingSettings.instance.ManualLabel);
            IReadOnlyDictionary<string, IReadOnlyList<string>> duplicates = AddressNaming.Duplicates(settings, renames);
            Debug.Log(Describe(renames, duplicates));
            if (duplicates.Count > 0)
            {
                throw new InvalidOperationException($"{duplicates.Count} addresses would be shared; see the log.");
            }

            ApplyPlan(settings, renames);
        }

        private static void ApplyPlan(AddressableAssetSettings settings, IReadOnlyList<AddressRename> renames)
        {
            AddressNaming.Apply(settings, renames);
            int files = RewriteProjectReferences(Renames(renames));
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"File-name addresses: {renames.Count} addresses changed, {files} files updated. Search code " +
                "for the old addresses listed above.");
        }

        /// <summary>Old address to new address, for addresses that were names of their own (not folder paths).</summary>
        public static IReadOnlyDictionary<string, string> Renames(IEnumerable<AddressRename> renames)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AddressRename rename in renames)
            {
                if (!string.IsNullOrEmpty(rename.OldAddress) && !map.ContainsKey(rename.OldAddress))
                {
                    map[rename.OldAddress] = rename.NewAddress;
                }
            }

            return map;
        }

        /// <summary>
        /// Replaces serialized YAML string values that equal an old address; returns the new text and how many values
        /// changed. Only whole values match, so 'scenes/menu' never changes 'scenes/menu-dark'.
        /// </summary>
        public static string RewriteReferences(string text, IReadOnlyDictionary<string, string> renames, out int count)
        {
            int changed = 0;
            string result = Regex.Replace(text, @"(?m)^(?<key>\s*(?:- )?[\w ]*:? ?)(?<quote>['""]?)(?<value>[^'""\r\n]+)\k<quote>(?<end>\r?)$",
                match =>
                {
                    if (!renames.TryGetValue(match.Groups["value"].Value, out string replacement))
                    {
                        return match.Value;
                    }

                    changed++;
                    return match.Groups["key"].Value + match.Groups["quote"].Value + replacement +
                        match.Groups["quote"].Value + match.Groups["end"].Value;
                });
            count = changed;
            return result;
        }

        private static int RewriteProjectReferences(IReadOnlyDictionary<string, string> renames)
        {
            int files = 0;
            foreach (string path in Directory.EnumerateFiles("Assets", "*.*", SearchOption.AllDirectories))
            {
                string normalized = path.Replace('\\', '/');
                if (!SerializedExtensions.Contains(Path.GetExtension(normalized)) ||
                    normalized.StartsWith("Assets/AddressableAssetsData/", StringComparison.Ordinal))
                {
                    continue;
                }

                string text = File.ReadAllText(normalized);
                string rewritten = RewriteReferences(text, renames, out int count);
                if (count > 0)
                {
                    File.WriteAllText(normalized, rewritten, new UTF8Encoding(false));
                    files++;
                }
            }

            return files;
        }

        private static string Describe(IReadOnlyList<AddressRename> renames,
            IReadOnlyDictionary<string, IReadOnlyList<string>> duplicates)
        {
            var text = new StringBuilder($"File-name addresses: {renames.Count} changes, {duplicates.Count} shared.\n");
            foreach (KeyValuePair<string, IReadOnlyList<string>> duplicate in duplicates)
            {
                text.AppendLine($"  SHARED '{duplicate.Key}': {string.Join(", ", duplicate.Value)}");
            }

            foreach (AddressRename rename in renames.OrderBy(rename => rename.Group).ThenBy(rename => rename.NewAddress))
            {
                text.AppendLine($"  [{rename.Group}] {rename.OldAddress} -> {rename.NewAddress}  ({rename.AssetPath})");
            }

            return text.ToString();
        }
    }
}
