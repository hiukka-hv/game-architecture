using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Resource.Tests")]

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    [InitializeOnLoad]
    internal static class ResourceAddressEditorUtility
    {
        private static readonly Dictionary<FilterKey, ResourceOption[]>
            FilteredOptionCache =
                new Dictionary<FilterKey, ResourceOption[]>();
        private static readonly HashSet<FilterKey> KnownFilters =
            new HashSet<FilterKey>();
        private static readonly Dictionary<
            ResourceOption[],
            Dictionary<string, MatchInfo>> MatchCache =
                new Dictionary<
                    ResourceOption[],
                    Dictionary<string, MatchInfo>>();

        private static ResourceOption[] _snapshot;
        private static bool _refreshScheduled;
        private static bool _filterRefreshScheduled;

        static ResourceAddressEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateCache;
            AddressableAssetSettings.OnModificationGlobal +=
                HandleAddressablesModification;
            Undo.undoRedoPerformed += InvalidateCache;
            ScheduleCacheRefresh();
        }

        internal static bool TryGetCachedOptions(
            Type assetType,
            string addressPrefix,
            out ResourceOption[] options)
        {
            FilterKey key = new FilterKey(assetType, addressPrefix);
            KnownFilters.Add(key);
            if (_snapshot == null)
            {
                options = Array.Empty<ResourceOption>();
                ScheduleCacheRefresh();
                return false;
            }

            if (FilteredOptionCache.TryGetValue(key, out options))
            {
                return true;
            }

            options = Array.Empty<ResourceOption>();
            ScheduleFilterRefresh();
            return false;
        }

        internal static ResourceOption[] GetOptions(
            Type assetType,
            string addressPrefix)
        {
            EnsureSnapshot();
            FilterKey key = new FilterKey(assetType, addressPrefix);
            KnownFilters.Add(key);
            if (!FilteredOptionCache.TryGetValue(
                    key,
                    out ResourceOption[] options))
            {
                options = Filter(
                    _snapshot,
                    key.AssetType,
                    key.AddressPrefix);
                FilteredOptionCache.Add(key, options);
                CacheMatches(options);
            }

            return options;
        }

        internal static int CountMatches(
            ResourceOption[] options,
            string address)
        {
            if (options != null &&
                MatchCache.TryGetValue(
                    options,
                    out Dictionary<string, MatchInfo> matches) &&
                !string.IsNullOrEmpty(address) &&
                matches.TryGetValue(address, out MatchInfo match))
            {
                return match.Count;
            }

            return 0;
        }

        internal static bool TryGetUniqueOption(
            ResourceOption[] options,
            string address,
            out ResourceOption option)
        {
            if (options != null &&
                MatchCache.TryGetValue(
                    options,
                    out Dictionary<string, MatchInfo> matches) &&
                !string.IsNullOrEmpty(address) &&
                matches.TryGetValue(address, out MatchInfo match) &&
                match.Count == 1)
            {
                option = match.Option;
                return true;
            }

            option = default;
            return false;
        }

        internal static bool MatchesSearch(
            string address,
            string display,
            string detail,
            string search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return true;
            }

            return Contains(address, search) ||
                   Contains(display, search) ||
                   Contains(detail, search);
        }

        internal static object GetSnapshotForTests()
        {
            EnsureSnapshot();
            return _snapshot;
        }

        internal static void InvalidateCache()
        {
            _snapshot = null;
            FilteredOptionCache.Clear();
            MatchCache.Clear();
            EditorApplication.delayCall -= RefreshFilteredOptions;
            _filterRefreshScheduled = false;
            ScheduleCacheRefresh();
        }

        internal static bool TryApplySelection(
            UnityEngine.Object[] targets, string propertyPath, string value,
            EditorUiSelectionSnapshot snapshot, ResourceOption[] original,
            Type assetType, string prefix)
        {
            if (!snapshot.IsCurrent())
            {
                return false;
            }

            InvalidateCache();
            if (!IsSelectionCurrent(original, GetOptions(assetType, prefix), value))
            {
                return false;
            }

            ApplySelection(targets, propertyPath, value);
            return true;
        }

        internal static bool IsSelectionCurrent(
            ResourceOption[] original, ResourceOption[] current, string value)
        {
            UnityEngine.Object oldAsset = null;
            UnityEngine.Object newAsset = null;
            int oldCount = 0;
            int newCount = 0;
            foreach (ResourceOption option in original)
            {
                if (option.Address == value)
                {
                    oldAsset = option.Asset;
                    oldCount++;
                }
            }
            foreach (ResourceOption option in current)
            {
                if (option.Address == value)
                {
                    newAsset = option.Asset;
                    newCount++;
                }
            }

            return oldCount == 1 && newCount == 1 && oldAsset != null && oldAsset == newAsset;
        }

        internal static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string value)
        {
            EditorUiProperty.ApplyStringToTargets(
                targets,
                propertyPath,
                value,
                "Select Resource Address");
        }

        private static ResourceOption[] BuildSnapshot()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return Array.Empty<ResourceOption>();
            }

            List<ResourceOption> options = new List<ResourceOption>();
            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;
            for (int groupIndex = 0;
                 groupIndex < groups.Count;
                 groupIndex++)
            {
                AddressableAssetGroup group = groups[groupIndex];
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

                    string path = AssetDatabase.GUIDToAssetPath(entry.guid);
                    UnityEngine.Object asset =
                        AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset == null)
                    {
                        continue;
                    }

                    options.Add(new ResourceOption(
                        entry.address,
                        asset.name,
                        $"{group.Name}  ·  {path}",
                        asset.GetType(), asset));
                }
            }

            options.Sort((left, right) => string.Compare(
                left.Address,
                right.Address,
                StringComparison.OrdinalIgnoreCase));
            return options.ToArray();
        }

        private static ResourceOption[] Filter(
            ResourceOption[] options,
            Type assetType,
            string addressPrefix)
        {
            string prefix = addressPrefix ?? string.Empty;
            List<ResourceOption> filtered = new List<ResourceOption>();
            for (int index = 0; index < options.Length; index++)
            {
                ResourceOption option = options[index];
                if (!assetType.IsAssignableFrom(option.AssetType) ||
                    (!string.IsNullOrEmpty(prefix) &&
                     !option.Address.StartsWith(
                         prefix,
                         StringComparison.Ordinal)))
                {
                    continue;
                }

                filtered.Add(option);
            }

            return filtered.ToArray();
        }

        private static bool Contains(string value, string search) =>
            !string.IsNullOrEmpty(value) &&
            value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;

        private static void HandleAddressablesModification(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData) => InvalidateCache();

        private static void EnsureSnapshot()
        {
            if (_snapshot != null)
            {
                return;
            }

            EditorApplication.delayCall -= RefreshCache;
            _refreshScheduled = false;
            RefreshCache();
        }

        private static void ScheduleCacheRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RefreshCache;
        }

        private static void ScheduleFilterRefresh()
        {
            if (_filterRefreshScheduled)
            {
                return;
            }

            _filterRefreshScheduled = true;
            EditorApplication.delayCall += RefreshFilteredOptions;
        }

        private static void RefreshCache()
        {
            EditorApplication.delayCall -= RefreshCache;
            EditorApplication.delayCall -= RefreshFilteredOptions;
            _refreshScheduled = false;
            _filterRefreshScheduled = false;
            _snapshot = BuildSnapshot();
            FilteredOptionCache.Clear();
            MatchCache.Clear();
            RefreshKnownFilters();
        }

        private static void RefreshFilteredOptions()
        {
            EditorApplication.delayCall -= RefreshFilteredOptions;
            _filterRefreshScheduled = false;
            if (_snapshot == null)
            {
                ScheduleCacheRefresh();
                return;
            }

            RefreshKnownFilters();
        }

        private static void RefreshKnownFilters()
        {
            foreach (FilterKey key in KnownFilters)
            {
                if (FilteredOptionCache.ContainsKey(key))
                {
                    continue;
                }

                ResourceOption[] options = Filter(
                    _snapshot,
                    key.AssetType,
                    key.AddressPrefix);
                FilteredOptionCache.Add(key, options);
                CacheMatches(options);
            }
        }

        private static void CacheMatches(ResourceOption[] options)
        {
            Dictionary<string, MatchInfo> matches =
                new Dictionary<string, MatchInfo>(StringComparer.Ordinal);
            for (int index = 0; index < options.Length; index++)
            {
                ResourceOption option = options[index];
                if (matches.TryGetValue(
                        option.Address,
                        out MatchInfo existing))
                {
                    matches[option.Address] = new MatchInfo(
                        existing.Option,
                        existing.Count + 1);
                }
                else
                {
                    matches.Add(
                        option.Address,
                        new MatchInfo(option, 1));
                }
            }

            MatchCache[options] = matches;
        }

        private readonly struct FilterKey : IEquatable<FilterKey>
        {
            public Type AssetType { get; }
            public string AddressPrefix { get; }

            public FilterKey(Type assetType, string addressPrefix)
            {
                AssetType = assetType ?? typeof(UnityEngine.Object);
                AddressPrefix = addressPrefix ?? string.Empty;
            }

            public bool Equals(FilterKey other) =>
                AssetType == other.AssetType &&
                string.Equals(
                    AddressPrefix,
                    other.AddressPrefix,
                    StringComparison.Ordinal);

            public override bool Equals(object obj) =>
                obj is FilterKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return (AssetType.GetHashCode() * 397) ^
                           StringComparer.Ordinal.GetHashCode(AddressPrefix);
                }
            }
        }

        private readonly struct MatchInfo
        {
            public ResourceOption Option { get; }
            public int Count { get; }

            public MatchInfo(ResourceOption option, int count)
            {
                Option = option;
                Count = count;
            }
        }

        internal readonly struct ResourceOption
        {
            public string Address { get; }
            public string Display { get; }
            public string Detail { get; }
            public Type AssetType { get; }
            public UnityEngine.Object Asset { get; }

            public ResourceOption(
                string address,
                string display,
                string detail,
                Type assetType,
                UnityEngine.Object asset = null)
            {
                Asset = asset;
                Address = address;
                Display = display;
                Detail = detail;
                AssetType = assetType;
            }
        }
    }
}
