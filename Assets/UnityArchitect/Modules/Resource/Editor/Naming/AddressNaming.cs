using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    /// <summary>One address change: an asset that will be addressed by its file name.</summary>
    public readonly struct AddressRename
    {
        public AddressRename(string guid, string assetPath, string oldAddress, string newAddress, string group)
        {
            Guid = guid;
            AssetPath = assetPath;
            OldAddress = oldAddress;
            NewAddress = newAddress;
            Group = group;
        }

        public string Guid { get; }
        public string AssetPath { get; }
        /// <summary>The current address; for an asset only included by an Addressable folder, its folder address.</summary>
        public string OldAddress { get; }
        public string NewAddress { get; }
        public string Group { get; }
    }

    /// <summary>
    /// The file-name address rule: every Addressable asset under Assets is addressed by its file name without the
    /// extension, in the group it already belongs to (an asset included by an Addressable folder gets its own entry
    /// in that folder's group). Assets or folders with the manual label are left alone. Stateless; editor main
    /// thread only.
    /// </summary>
    public static class AddressNaming
    {
        public static string AddressOf(string assetPath) => Path.GetFileNameWithoutExtension(assetPath ?? string.Empty);

        /// <summary>Every change the rule would make in <paramref name="settings"/>.</summary>
        public static IReadOnlyList<AddressRename> Plan(AddressableAssetSettings settings, string manualLabel)
        {
            var renames = new List<AddressRename>();
            if (settings == null)
            {
                return renames;
            }

            foreach (AddressableAssetEntry entry in ExplicitEntries(settings))
            {
                if (!IsManaged(entry, manualLabel))
                {
                    continue;
                }

                if (AssetDatabase.IsValidFolder(entry.AssetPath))
                {
                    AddFolderChildren(settings, entry, renames);
                }
                else if (!string.Equals(entry.address, AddressOf(entry.AssetPath), StringComparison.Ordinal))
                {
                    renames.Add(new AddressRename(entry.guid, entry.AssetPath, entry.address,
                        AddressOf(entry.AssetPath), entry.parentGroup.Name));
                }
            }

            return renames;
        }

        /// <summary>Addresses that more than one asset would share once <paramref name="renames"/> are applied.</summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<string>> Duplicates(AddressableAssetSettings settings,
            IReadOnlyList<AddressRename> renames)
        {
            var final = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AddressableAssetEntry entry in ExplicitEntries(settings))
            {
                if (!AssetDatabase.IsValidFolder(entry.AssetPath))
                {
                    final[entry.guid] = entry.address;
                }
            }

            foreach (AddressRename rename in renames)
            {
                final[rename.Guid] = rename.NewAddress;
            }

            return final.GroupBy(pair => pair.Value, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .ToDictionary(group => group.Key,
                    group => (IReadOnlyList<string>)group.Select(pair => AssetDatabase.GUIDToAssetPath(pair.Key))
                        .OrderBy(path => path, StringComparer.Ordinal).ToList(),
                    StringComparer.Ordinal);
        }

        /// <summary>Applies <paramref name="renames"/>; returns how many entries changed.</summary>
        public static int Apply(AddressableAssetSettings settings, IReadOnlyList<AddressRename> renames)
        {
            int changed = 0;
            foreach (AddressRename rename in renames)
            {
                AddressableAssetEntry entry = settings.FindAssetEntry(rename.Guid);
                if (entry == null || entry.IsSubAsset)
                {
                    AddressableAssetGroup group = settings.FindGroup(rename.Group);
                    if (group == null)
                    {
                        continue;
                    }

                    entry = settings.CreateOrMoveEntry(rename.Guid, group, false, false);
                }

                if (entry != null && !string.Equals(entry.address, rename.NewAddress, StringComparison.Ordinal))
                {
                    entry.SetAddress(rename.NewAddress, false);
                    changed++;
                }
            }

            if (changed > 0)
            {
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.BatchModification, null, true, true);
            }

            return changed;
        }

        /// <summary>The changes the rule makes for the given assets only (after an import, move or new entry).</summary>
        public static IReadOnlyList<AddressRename> PlanFor(AddressableAssetSettings settings, string manualLabel,
            IEnumerable<string> assetPaths)
        {
            var renames = new List<AddressRename>();
            foreach (string path in assetPaths.Distinct(StringComparer.Ordinal))
            {
                if (!IsAssetPath(path) || AssetDatabase.IsValidFolder(path))
                {
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(path);
                AddressableAssetEntry entry = settings.FindAssetEntry(guid);
                if (entry != null && !entry.IsSubAsset)
                {
                    if (IsManaged(entry, manualLabel) &&
                        !string.Equals(entry.address, AddressOf(path), StringComparison.Ordinal))
                    {
                        renames.Add(new AddressRename(guid, path, entry.address, AddressOf(path),
                            entry.parentGroup.Name));
                    }

                    continue;
                }

                AddressableAssetEntry folder = ContainingFolderEntry(settings, path);
                if (folder != null && IsManaged(folder, manualLabel))
                {
                    renames.Add(new AddressRename(guid, path, entry?.address ?? folder.address, AddressOf(path),
                        folder.parentGroup.Name));
                }
            }

            return renames;
        }

        internal static bool IsManaged(AddressableAssetEntry entry, string manualLabel)
        {
            return entry?.parentGroup != null && !entry.parentGroup.ReadOnly && !entry.ReadOnly &&
                IsAssetPath(entry.AssetPath) && !entry.labels.Contains(manualLabel) &&
                !entry.AssetPath.StartsWith(settingsFolder, StringComparison.Ordinal);
        }

        private const string settingsFolder = "Assets/AddressableAssetsData";

        private static bool IsAssetPath(string path) =>
            !string.IsNullOrEmpty(path) && path.StartsWith("Assets/", StringComparison.Ordinal);

        private static IEnumerable<AddressableAssetEntry> ExplicitEntries(AddressableAssetSettings settings) =>
            settings.groups.Where(group => group != null).SelectMany(group => group.entries).ToList();

        private static void AddFolderChildren(AddressableAssetSettings settings, AddressableAssetEntry folder,
            List<AddressRename> renames)
        {
            var children = new List<AddressableAssetEntry>();
            folder.GatherAllAssets(children, false, true, false);
            foreach (AddressableAssetEntry child in children)
            {
                if (child.IsSubAsset && !AssetDatabase.IsValidFolder(child.AssetPath) && IsAssetPath(child.AssetPath))
                {
                    renames.Add(new AddressRename(child.guid, child.AssetPath, child.address,
                        AddressOf(child.AssetPath), folder.parentGroup.Name));
                }
            }
        }

        // The nearest Addressable folder that includes the asset, if any.
        private static AddressableAssetEntry ContainingFolderEntry(AddressableAssetSettings settings, string path)
        {
            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            while (!string.IsNullOrEmpty(folder) && folder != "Assets")
            {
                AddressableAssetEntry entry = settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(folder));
                if (entry != null && !entry.IsSubAsset)
                {
                    return entry;
                }

                folder = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            }

            return null;
        }

        internal static AddressableAssetSettings ProjectSettings => AddressableAssetSettingsDefaultObject.Settings;
    }
}
