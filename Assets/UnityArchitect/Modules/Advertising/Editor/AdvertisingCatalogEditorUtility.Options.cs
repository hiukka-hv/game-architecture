using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    internal static partial class AdvertisingCatalogEditorUtility
    {
        internal readonly struct AdTypeOption
        {
            public Type Type { get; }
            public AdvertisingFormatAttribute Format { get; }

            public AdTypeOption(Type type, AdvertisingFormatAttribute format)
            {
                Type = type;
                Format = format;
            }
        }

        internal readonly struct PlacementOwner
        {
            public AdvertisingCatalog Catalog { get; }
            public UnityAdvertisingProviderFactoryAsset Provider { get; }
            public string Error { get; }

            public bool IsValid =>
                Catalog != null && Provider != null &&
                string.IsNullOrEmpty(Error);

            public PlacementOwner(
                AdvertisingCatalog catalog,
                UnityAdvertisingProviderFactoryAsset provider,
                string error)
            {
                Catalog = catalog;
                Provider = provider;
                Error = error ?? string.Empty;
            }
        }

        internal readonly struct PlacementOption
        {
            public string Id { get; }
            public string Label { get; }
            public string Detail { get; }
            public string Tooltip { get; }
            public string FormatKey { get; }
            public AdvertisingBehavior Behavior { get; }
            public string ProviderName { get; }
            public int MatchCount { get; }
            public AdvertisingCatalog Catalog { get; }

            public PlacementOption(
                string id,
                string label,
                string detail,
                string tooltip,
                string formatKey,
                AdvertisingBehavior behavior,
                string providerName,
                int matchCount = 1,
                AdvertisingCatalog catalog = null)
            {
                Id = id;
                Label = label;
                Detail = detail;
                Tooltip = tooltip;
                FormatKey = formatKey;
                Behavior = behavior;
                ProviderName = providerName;
                MatchCount = matchCount;
                Catalog = catalog;
            }

            public PlacementOption WithMatchCount(int matchCount)
            {
                return new PlacementOption(
                    Id,
                    Label,
                    Detail,
                    Tooltip,
                    FormatKey,
                    Behavior,
                    ProviderName,
                    matchCount,
                    Catalog);
            }
        }

        public static PlacementOption[] GetPlacementOptions()
        {
            if (_cachedOptions != null)
            {
                return _cachedOptions;
            }

            RefreshPlacementOptions();
            return _cachedOptions;
        }

        public static PlacementOption[] GetPlacementOptions(AdvertisingBehavior behavior)
        {
            return GetPlacementOptions(behavior, null);
        }

        public static PlacementOption[] GetPlacementOptions(AdvertisingBehavior behavior, string formatKey)
        {
            var filter = new PlacementFilter(behavior, formatKey);
            if (FilteredOptions.TryGetValue(filter, out PlacementOption[] cached))
            {
                return cached;
            }

            cached = BuildFilteredOptions(GetPlacementOptions(), filter);
            FilteredOptions[filter] = cached;
            return cached;
        }

        internal static bool TryGetCachedPlacementOptions(out PlacementOption[] options)
        {
            options = _cachedOptions;
            if (options != null)
            {
                return true;
            }

            if (!_placementRefreshScheduled)
            {
                SchedulePlacementRefresh();
            }
            options = Array.Empty<PlacementOption>();
            return false;
        }

        internal static bool TryGetCachedPlacementOptions(
            AdvertisingBehavior behavior,
            string formatKey,
            out PlacementOption[] options)
        {
            var filter = new PlacementFilter(behavior, formatKey);
            if (FilteredOptions.TryGetValue(filter, out options))
            {
                return true;
            }

            PendingFilters.Add(filter);
            if (!_placementRefreshScheduled)
            {
                SchedulePlacementRefresh();
            }
            options = Array.Empty<PlacementOption>();
            return false;
        }

        internal static PlacementOption[] GetCatalogOptions(AdvertisingCatalog catalog)
        {
            return catalog == null ? Array.Empty<PlacementOption>() : BuildPlacementOptions(new[] { catalog });
        }

        private static PlacementOption[] BuildPlacementOptions(AdvertisingCatalog[] catalogs)
        {
            var options = new List<PlacementOption>();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog catalog = catalogs[catalogIndex];

                for (int placementIndex = 0;
                     placementIndex < catalog.Placements.Count;
                     placementIndex++)
                {
                    AdvertisingPlacementAsset placement =
                        catalog.Placements[placementIndex];

                    if (placement == null ||
                        string.IsNullOrWhiteSpace(placement.PlacementKey))
                    {
                        continue;
                    }

                    string provider = FindProviderName(catalog, placement);
                    AdvertisingFormatAttribute format =
                        AdvertisingAdMetadata.GetFormat(placement.GetType());
                    string formatName = format?.DisplayName ??
                                        placement.FormatKey;
                    string behaviorName = ObjectNames.NicifyVariableName(placement.Behavior.ToString());
                    string detail =
                        $"{formatName} · {behaviorName} · {provider} · " +
                        catalog.name;
                    options.Add(
                        new PlacementOption(
                            placement.PlacementKey,
                            $"{placement.PlacementKey} — {formatName} — " +
                            provider,
                            detail,
                            $"{placement.PlacementKey}\nFormat: " +
                            $"{formatName}\nBehavior: {behaviorName}\n" +
                            $"Provider: {provider}\nCatalog: {catalog.name}",
                            placement.FormatKey,
                            placement.Behavior,
                            provider, catalog: catalog));
                }
            }

            options.Sort((left, right) => string.Compare( left.Label, right.Label, StringComparison.OrdinalIgnoreCase));
            return CreateSnapshot(options);
        }

        private static void RefreshPlacementOptions()
        {
            if (_placementRefreshScheduled)
            {
                EditorApplication.update -=
                    RefreshPlacementOptionsWhenIdle;
                _placementRefreshScheduled = false;
            }

            _cachedOptions = BuildPlacementOptions(LoadCatalogs());
            RebuildPendingFilters();
        }

        private static PlacementOption[] BuildFilteredOptions(PlacementOption[] all, PlacementFilter filter)
        {
            var filtered = new List<PlacementOption>(all.Length);

            for (int index = 0; index < all.Length; index++)
            {
                if (all[index].Behavior == filter.Behavior &&
                    (filter.FormatKey == null ||
                     string.Equals(
                         all[index].FormatKey,
                         filter.FormatKey,
                         StringComparison.Ordinal)))
                {
                    filtered.Add(all[index]);
                }
            }

            return CreateSnapshot(filtered);
        }

        private static PlacementOption[] CreateSnapshot(List<PlacementOption> options)
        {
            var matchCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 0; index < options.Count; index++)
            {
                string id = options[index].Id;
                matchCounts.TryGetValue(id, out int count);
                matchCounts[id] = count + 1;
            }

            var snapshot = new PlacementOption[options.Count];
            for (int index = 0; index < options.Count; index++)
            {
                PlacementOption option = options[index];
                snapshot[index] = option.WithMatchCount(matchCounts[option.Id]);
            }

            return snapshot;
        }

        private static void SchedulePlacementRefresh()
        {
            _placementRefreshDueTime =
                EditorApplication.timeSinceStartup +
                RefreshDebounceSeconds;
            EditorApplication.update -= RefreshPlacementOptionsWhenIdle;
            _placementRefreshScheduled = true;
            EditorApplication.update += RefreshPlacementOptionsWhenIdle;
        }

        private static void RefreshPlacementOptionsWhenIdle()
        {
            if (EditorApplication.timeSinceStartup <
                _placementRefreshDueTime)
            {
                return;
            }

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                _placementRefreshDueTime =
                    EditorApplication.timeSinceStartup +
                    RefreshDebounceSeconds;
                return;
            }

            EditorApplication.update -= RefreshPlacementOptionsWhenIdle;
            _placementRefreshScheduled = false;
            if (_cachedOptions == null)
            {
                RefreshPlacementOptions();
            }
            else
            {
                RebuildPendingFilters();
            }

            GetProviderTypeOptions();
            GetAdAssetTypes();
            InternalEditorUtility.RepaintAllViews();
        }

        private static void RebuildPendingFilters()
        {
            if (PendingFilters.Count == 0)
            {
                return;
            }

            foreach (PlacementFilter filter in PendingFilters)
            {
                FilteredOptions[filter] = BuildFilteredOptions(_cachedOptions, filter);
            }

            PendingFilters.Clear();
        }

        private readonly struct PlacementFilter :
            IEquatable<PlacementFilter>
        {
            public AdvertisingBehavior Behavior { get; }
            public string FormatKey { get; }

            public PlacementFilter(AdvertisingBehavior behavior, string formatKey)
            {
                Behavior = behavior;
                FormatKey = string.IsNullOrEmpty(formatKey)
                    ? null
                    : formatKey;
            }

            public bool Equals(PlacementFilter other)
            {
                return Behavior == other.Behavior &&
                       string.Equals(FormatKey, other.FormatKey, StringComparison.Ordinal);
            }

            public override bool Equals(object obj)
            {
                return obj is PlacementFilter other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((int)Behavior * 397) ^
                           (FormatKey == null
                               ? 0
                               : StringComparer.Ordinal.GetHashCode(
                                   FormatKey));
                }
            }
        }
    }
}
