using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditorInternal;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    public static partial class AudioAddressableEditorUtility
    {
        public static void CollectEntries(List<AudioEntryInfo> entries, List<string> issues)
        {
            CollectEntries(AddressableAssetSettingsDefaultObject.Settings, entries, issues);
        }

        internal static void CollectEntries(AddressableAssetSettings settings, List<AudioEntryInfo> entries, List<string> issues)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (issues == null)
            {
                throw new ArgumentNullException(nameof(issues));
            }

            entries.Clear();
            issues.Clear();
            if (settings == null)
            {
                issues.Add("AddressableAssetSettings is not configured.");
                return;
            }

            Dictionary<string, List<AddressableAssetEntry>> addressIndex = BuildAddressIndex(settings);
            foreach (AddressableAssetGroup group in settings.groups)
            {
                if (group != null)
                {
                    CollectGroupEntries(group, addressIndex, entries, issues);
                }
            }

            entries.Sort(CompareEntries);
        }

        private static void CollectGroupEntries(AddressableAssetGroup group,
            Dictionary<string, List<AddressableAssetEntry>> addressIndex, List<AudioEntryInfo> entries,
            List<string> issues)
        {
            foreach (AddressableAssetEntry entry in group.entries)
            {
                if (entry == null)
                {
                    continue;
                }

                string assetPath = AssetDatabase.GUIDToAssetPath(entry.guid);
                AudioClip clip = AssetDatabase.LoadMainAssetAtPath(assetPath) as AudioClip;
                if (clip == null)
                {
                    continue;
                }

                string address = entry.address;
                if (string.IsNullOrWhiteSpace(address))
                {
                    issues.Add($"AudioClip '{assetPath}' has an empty address.");
                    continue;
                }

                if (addressIndex[address].Count > 1)
                {
                    issues.Add($"Audio address '{address}' has multiple direct Addressables owners, including '{assetPath}'.");
                }

                entries.Add(new AudioEntryInfo(address, group.Name, assetPath, clip));
            }
        }

        private static int CompareEntries(AudioEntryInfo left, AudioEntryInfo right)
        {
            int comparison = StringComparer.OrdinalIgnoreCase.Compare(left.Address, right.Address);
            if (comparison == 0)
            {
                comparison = StringComparer.Ordinal.Compare(left.Address, right.Address);
            }

            return comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.AssetPath, right.AssetPath);
        }

        public static AudioEntryInfo[] GetEntries()
        {
            if (_cachedEntries == null)
            {
                RefreshEntryCache();
            }

            return (AudioEntryInfo[])_cachedEntries.Clone();
        }

        internal static bool TryGetCachedEntries(out AudioEntryInfo[] entries)
        {
            bool isReady = _cachedEntries != null;
            entries = _cachedEntries ?? Array.Empty<AudioEntryInfo>();
            return isReady;
        }

        internal static int GetCachedEntryMatchCount(string address)
        {
            if (string.IsNullOrEmpty(address) ||
                _cachedEntryMatchCounts == null)
            {
                return 0;
            }

            return _cachedEntryMatchCounts.TryGetValue(address, out int count)
                    ? count
                    : 0;
        }

        internal static void InvalidateEntryCache()
        {
            _cachedEntries = null;
            _cachedEntryMatchCounts = null;
            ScheduleEntryCacheRefresh();
        }

        internal static void RefreshEntryCacheForTests()
        {
            RefreshEntryCache();
        }

        private static void ScheduleEntryCacheRefresh()
        {
            if (_entryRefreshScheduled)
            {
                return;
            }

            _entryRefreshScheduled = true;
            EditorApplication.delayCall += RefreshEntryCache;
        }

        private static void RefreshEntryCache()
        {
            if (_entryRefreshScheduled)
            {
                EditorApplication.delayCall -= RefreshEntryCache;
                _entryRefreshScheduled = false;
            }

            var entries = new List<AudioEntryInfo>();
            var issues = new List<string>();
            CollectEntries(entries, issues);
            _cachedEntries = entries.ToArray();
            _cachedEntryMatchCounts = BuildMatchCounts(AddressableAssetSettingsDefaultObject.Settings, _cachedEntries);
            EntryDiscoveryCount++;
            InternalEditorUtility.RepaintAllViews();
        }

        internal static Dictionary<string, int> BuildMatchCounts(AddressableAssetSettings settings, IReadOnlyList<AudioEntryInfo> entries)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, List<AddressableAssetEntry>> index = BuildAddressIndex(settings);
            foreach (AudioEntryInfo entry in entries)
            {
                if (entry.Clip != null && index.TryGetValue(entry.Address, out List<AddressableAssetEntry> owners))
                {
                    counts[entry.Address] = owners.Count;
                }
            }

            return counts;
        }

        private static void HandleAddressablesModification(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData) => InvalidateEntryCache();

        public static string BuildDefaultAddress(AudioClip clip)
        {
            return clip == null ? string.Empty : $"Audio/{clip.name}";
        }

        private static Dictionary<string, List<AddressableAssetEntry>> BuildAddressIndex(AddressableAssetSettings settings)
        {
            var index = new Dictionary<string, List<AddressableAssetEntry>>(StringComparer.Ordinal);
            if (settings == null)
            {
                return index;
            }

            foreach (AddressableAssetGroup group in settings.groups)
            {
                if (group == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in group.entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.address))
                    {
                        continue;
                    }

                    if (!index.TryGetValue(entry.address, out List<AddressableAssetEntry> owners))
                    {
                        owners = new List<AddressableAssetEntry>();
                        index.Add(entry.address, owners);
                    }

                    owners.Add(entry);
                }
            }

            return index;
        }

        private static void ValidateUniqueAddress(Dictionary<string, List<AddressableAssetEntry>> index, string ownerGuid, string address)
        {
            if (!index.TryGetValue(address, out List<AddressableAssetEntry> owners))
            {
                return;
            }

            foreach (AddressableAssetEntry entry in owners)
            {
                if (!string.Equals(entry.guid, ownerGuid, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Address '{address}' is already owned by '{AssetDatabase.GUIDToAssetPath(entry.guid)}'.");
                }
            }
        }
    }
}
