using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [InitializeOnLoad]
    internal static partial class AdvertisingCatalogEditorUtility
    {
        private const double RefreshDebounceSeconds = 0.15d;
        internal readonly struct ProviderTypeOption
        {
            public Type Type { get; }
            public string Key { get; }
            public string DisplayName { get; }

            public ProviderTypeOption(Type type, string key, string displayName)
            {
                Type = type;
                Key = key;
                DisplayName = displayName;
            }
        }

        private static PlacementOption[] _cachedOptions;
        private static AdvertisingCatalog[] _cachedCatalogs;
        private static readonly Dictionary<PlacementFilter, PlacementOption[]>
            FilteredOptions =
                new Dictionary<PlacementFilter, PlacementOption[]>();
        private static readonly HashSet<PlacementFilter> PendingFilters =
            new HashSet<PlacementFilter>();
        private static ProviderTypeOption[] _cachedProviderTypes;
        private static Type[] _cachedAdAssetTypes;
        private static bool _placementRefreshScheduled;
        private static double _placementRefreshDueTime;

        static AdvertisingCatalogEditorUtility()
        {
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            SchedulePlacementRefresh();
        }

        private static readonly Dictionary<AdvertisingCatalog, PlacementOption[]> ScopedOptions =
            new Dictionary<AdvertisingCatalog, PlacementOption[]>();

        internal static PlacementOption[] ScopeOptions(AdvertisingCatalog catalog, PlacementOption[] source)
        {
            if (catalog == null)
            {
                return Array.Empty<PlacementOption>();
            }

            if (ScopedOptions.TryGetValue(catalog, out PlacementOption[] cached))
            {
                return cached;
            }

            List<PlacementOption> selected = new List<PlacementOption>();
            foreach (PlacementOption option in source)
            {
                if (option.Catalog == catalog)
                {
                    selected.Add(option);
                }
            }

            cached = CreateSnapshot(selected);
            ScopedOptions[catalog] = cached;
            return cached;
        }

        public static AdTypeOption[] GetAdTypeOptions(UnityAdvertisingProviderFactoryAsset provider)
        {
            if (provider == null)
            {
                return Array.Empty<AdTypeOption>();
            }

            var options = new List<AdTypeOption>();
            Type providerType = provider.GetType();

            Type[] adAssetTypes = GetAdAssetTypes();
            for (int index = 0; index < adAssetTypes.Length; index++)
            {
                Type type = adAssetTypes[index];
                if (type.IsAbstract ||
                    type.IsGenericTypeDefinition ||
                    type.GetCustomAttributes(typeof(ObsoleteAttribute), false)
                        .Length > 0)
                {
                    continue;
                }

                AdvertisingProviderAdAttribute providerAd =
                    AdvertisingAdMetadata.GetProviderAd(type);
                AdvertisingFormatAttribute format =
                    AdvertisingAdMetadata.GetFormat(type);

                if (providerAd == null ||
                    providerAd.ProviderType != providerType ||
                    format == null ||
                    !provider.SupportsAdAssetType(type))
                {
                    continue;
                }

                options.Add(new AdTypeOption(type, format));
            }

            options.Sort(
                (left, right) =>
                {
                    int byFormat = string.Compare(
                        left.Format.DisplayName,
                        right.Format.DisplayName,
                        StringComparison.OrdinalIgnoreCase);
                    return byFormat != 0
                        ? byFormat
                        : string.Compare(left.Type.Name, right.Type.Name, StringComparison.OrdinalIgnoreCase);
                });
            return options.ToArray();
        }

        private static Type[] GetAdAssetTypes()
        {
            if (_cachedAdAssetTypes != null)
            {
                return _cachedAdAssetTypes;
            }

            var types = new List<Type>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         AdvertisingPlacementAsset>())
            {
                types.Add(type);
            }

            _cachedAdAssetTypes = types.ToArray();
            return _cachedAdAssetTypes;
        }

        public static int CountBindingsOfType(UnityAdvertisingProviderFactoryAsset provider, Type adAssetType)
        {
            if (provider == null || adAssetType == null)
            {
                return 0;
            }

            int count = 0;

            for (int index = 0; index < provider.Bindings.Count; index++)
            {
                AdvertisingPlacementAsset placement =
                    provider.Bindings[index]?.Placement;

                if (placement != null && placement.GetType() == adAssetType)
                {
                    count++;
                }
            }

            return count;
        }

        public static void Invalidate()
        {
            ScopedOptions.Clear();
            _cachedOptions = null;
            _cachedCatalogs = null;
            FilteredOptions.Clear();
            SchedulePlacementRefresh();
        }

        private static bool Matches(string left, string right)
        {
            return !string.IsNullOrWhiteSpace(left) &&
                   !string.IsNullOrWhiteSpace(right) &&
                   string.Equals(left.Trim(), right.Trim(), StringComparison.Ordinal);
        }

        private static AdvertisingCatalog[] LoadCatalogs()
        {
            if (_cachedCatalogs != null)
            {
                return _cachedCatalogs;
            }

            string[] guids = AssetDatabase.FindAssets("t:AdvertisingCatalog");
            var catalogs = new List<AdvertisingCatalog>(guids.Length);

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                AdvertisingCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<AdvertisingCatalog>(path);

                if (catalog != null)
                {
                    catalogs.Add(catalog);
                }
            }

            _cachedCatalogs = catalogs.ToArray();
            return _cachedCatalogs;
        }
    }
}
