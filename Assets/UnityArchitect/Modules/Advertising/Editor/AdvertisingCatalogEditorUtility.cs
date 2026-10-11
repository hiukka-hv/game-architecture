using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [InitializeOnLoad]
    internal static class AdvertisingCatalogEditorUtility
    {
        private const double RefreshDebounceSeconds = 0.15d;
        internal readonly struct ProviderTypeOption
        {
            public Type Type { get; }
            public string Key { get; }
            public string DisplayName { get; }

            public ProviderTypeOption(
                Type type,
                string key,
                string displayName)
            {
                Type = type;
                Key = key;
                DisplayName = displayName;
            }
        }

        internal readonly struct AdTypeOption
        {
            public Type Type { get; }
            public AdvertisingFormatAttribute Format { get; }

            public AdTypeOption(
                Type type,
                AdvertisingFormatAttribute format)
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

        public static PlacementOption[] GetPlacementOptions()
        {
            if (_cachedOptions != null)
            {
                return _cachedOptions;
            }

            RefreshPlacementOptions();
            return _cachedOptions;
        }

        internal static bool TryGetCachedPlacementOptions(
            out PlacementOption[] options)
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
                        AdvertisingAdMetadata.GetFormat(
                            placement.GetType());
                    string formatName = format?.DisplayName ??
                                        placement.FormatKey;
                    string behaviorName = ObjectNames.NicifyVariableName(
                        placement.Behavior.ToString());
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

            options.Sort(
                (left, right) => string.Compare(
                    left.Label,
                    right.Label,
                    StringComparison.OrdinalIgnoreCase));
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

        public static PlacementOption[] GetPlacementOptions(
            AdvertisingBehavior behavior)
        {
            return GetPlacementOptions(behavior, null);
        }

        public static PlacementOption[] GetPlacementOptions(
            AdvertisingBehavior behavior,
            string formatKey)
        {
            var filter = new PlacementFilter(behavior, formatKey);
            if (FilteredOptions.TryGetValue(
                    filter,
                    out PlacementOption[] cached))
            {
                return cached;
            }

            cached = BuildFilteredOptions(
                GetPlacementOptions(),
                filter);
            FilteredOptions[filter] = cached;
            return cached;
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

        private static PlacementOption[] BuildFilteredOptions(
            PlacementOption[] all,
            PlacementFilter filter)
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

        private static PlacementOption[] CreateSnapshot(
            List<PlacementOption> options)
        {
            var matchCounts = new Dictionary<string, int>(
                StringComparer.Ordinal);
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
                snapshot[index] = option.WithMatchCount(
                    matchCounts[option.Id]);
            }

            return snapshot;
        }

        public static ProviderTypeOption[] GetProviderTypeOptions()
        {
            if (_cachedProviderTypes != null)
            {
                return _cachedProviderTypes;
            }

            var options = new List<ProviderTypeOption>();

            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         UnityAdvertisingProviderFactoryAsset>())
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition)
                {
                    continue;
                }

                AdvertisingProviderAttribute provider =
                    AdvertisingAdMetadata.GetProvider(type);

                if (provider == null)
                {
                    continue;
                }

                options.Add(
                    new ProviderTypeOption(
                        type,
                        provider.Key,
                        provider.DisplayName));
            }

            options.Sort(
                (left, right) => string.Compare(
                    left.DisplayName,
                    right.DisplayName,
                    StringComparison.OrdinalIgnoreCase));
            _cachedProviderTypes = options.ToArray();
            return _cachedProviderTypes;
        }

        public static bool TryAdoptExistingProvider(
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset provider,
            out string error)
        {
            error = GetProviderAdoptionError(catalog, provider);

            if (!string.IsNullOrEmpty(error))
            {
                return false;
            }

            Undo.RecordObject(catalog, "Add Existing Advertising Provider");
            var serialized = new SerializedObject(catalog);
            serialized.Update();
            SerializedProperty providers = serialized.FindProperty("providers");
            SerializedProperty placements = serialized.FindProperty("placements");
            int providerIndex = providers.arraySize;
            providers.arraySize++;
            providers.GetArrayElementAtIndex(providerIndex)
                .objectReferenceValue = provider;

            for (int index = 0; index < provider.Bindings.Count; index++)
            {
                AdvertisingPlacementAsset placement =
                    provider.Bindings[index].Placement;

                if (catalog.Contains(placement))
                {
                    continue;
                }

                int placementIndex = placements.arraySize;
                placements.arraySize++;
                placements.GetArrayElementAtIndex(placementIndex)
                    .objectReferenceValue = placement;
            }

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Invalidate();
            return true;
        }

        private static string GetProviderAdoptionError(
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset provider)
        {
            if (catalog == null)
            {
                return "Select or create an Advertising Catalog first.";
            }

            if (provider == null)
            {
                return "Choose an existing Advertising provider asset.";
            }

            if (AdvertisingAdMetadata.GetProvider(provider.GetType()) == null)
            {
                return $"Asset '{provider.name}' does not declare Advertising provider metadata.";
            }

            for (int index = 0; index < catalog.Providers.Count; index++)
            {
                UnityAdvertisingProviderFactoryAsset registered =
                    catalog.Providers[index];

                if (registered == null)
                {
                    return $"Catalog '{catalog.name}' has a missing provider at index {index}. Repair it before adding another provider.";
                }

                if (ReferenceEquals(registered, provider))
                {
                    return $"Provider '{provider.name}' is already registered in catalog '{catalog.name}'.";
                }

                if (registered.GetType() == provider.GetType())
                {
                    return $"Catalog '{catalog.name}' already contains provider type '{provider.GetType().Name}'. Keep one asset per concrete provider type.";
                }
            }

            AdvertisingCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog candidate = catalogs[catalogIndex];

                if (ReferenceEquals(candidate, catalog))
                {
                    continue;
                }

                for (int providerIndex = 0;
                     providerIndex < candidate.Providers.Count;
                     providerIndex++)
                {
                    if (ReferenceEquals(
                            candidate.Providers[providerIndex],
                            provider))
                    {
                        return $"Provider '{provider.name}' is already registered in catalog '{candidate.name}'. A provider asset can have only one catalog owner.";
                    }
                }
            }

            var adopted = new HashSet<AdvertisingPlacementAsset>();
            var adoptedKeys = new HashSet<string>(StringComparer.Ordinal);
            var routed = new List<AdvertisingPlacementAsset>(
                provider.Bindings.Count);

            for (int bindingIndex = 0;
                 bindingIndex < provider.Bindings.Count;
                 bindingIndex++)
            {
                UnityAdvertisingProviderBinding binding =
                    provider.Bindings[bindingIndex];
                AdvertisingPlacementAsset placement = binding?.Placement;

                if (placement == null)
                {
                    return $"Provider '{provider.name}' binding at index {bindingIndex} has no placement asset.";
                }

                if (!adopted.Add(placement))
                {
                    return $"Provider '{provider.name}' binds placement '{placement.name}' more than once.";
                }

                if (!provider.SupportsAdAssetType(placement.GetType()))
                {
                    return $"Provider '{provider.name}' does not support placement type '{placement.GetType().Name}'.";
                }

                try
                {
                    placement.Validate();
                }
                catch (Exception exception)
                {
                    return $"Placement '{placement.name}' is invalid: {exception.Message}";
                }

                if (!adoptedKeys.Add(placement.PlacementKey))
                {
                    return $"Provider '{provider.name}' contains more than one placement with key '{placement.PlacementKey}'.";
                }

                string ownershipError = FindAdoptionOwnershipError(
                    catalogs,
                    catalog,
                    provider,
                    placement);

                if (!string.IsNullOrEmpty(ownershipError))
                {
                    return ownershipError;
                }

                routed.Add(placement);
            }

            if (routed.Count == 0)
            {
                return string.Empty;
            }

            try
            {
                provider.Validate(routed);
                return string.Empty;
            }
            catch (Exception exception)
            {
                return $"Provider '{provider.name}' is invalid: {exception.Message}";
            }
        }

        private static string FindAdoptionOwnershipError(
            AdvertisingCatalog[] catalogs,
            AdvertisingCatalog targetCatalog,
            UnityAdvertisingProviderFactoryAsset adoptedProvider,
            AdvertisingPlacementAsset adoptedPlacement)
        {
            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog catalog = catalogs[catalogIndex];

                for (int placementIndex = 0;
                     placementIndex < catalog.Placements.Count;
                     placementIndex++)
                {
                    AdvertisingPlacementAsset existing =
                        catalog.Placements[placementIndex];

                    if (existing == null)
                    {
                        continue;
                    }

                    bool sameAsset = ReferenceEquals(
                        existing,
                        adoptedPlacement);
                    bool sameKey = string.Equals(
                        existing.PlacementKey,
                        adoptedPlacement.PlacementKey,
                        StringComparison.Ordinal);

                    if (!sameAsset && !sameKey)
                    {
                        continue;
                    }

                    if (!ReferenceEquals(catalog, targetCatalog))
                    {
                        return $"Placement '{adoptedPlacement.PlacementKey}' is already registered in catalog '{catalog.name}'.";
                    }

                    if (!sameAsset)
                    {
                        return $"Catalog '{catalog.name}' already contains another placement with key '{adoptedPlacement.PlacementKey}'.";
                    }

                    for (int providerIndex = 0;
                         providerIndex < catalog.Providers.Count;
                         providerIndex++)
                    {
                        UnityAdvertisingProviderFactoryAsset provider =
                            catalog.Providers[providerIndex];

                        if (provider == null ||
                            ReferenceEquals(provider, adoptedProvider))
                        {
                            continue;
                        }

                        for (int bindingIndex = 0;
                             bindingIndex < provider.Bindings.Count;
                             bindingIndex++)
                        {
                            if (ReferenceEquals(
                                    provider.Bindings[bindingIndex]?.Placement,
                                    existing))
                            {
                                return $"Placement '{adoptedPlacement.PlacementKey}' is already owned by provider '{provider.name}' in catalog '{catalog.name}'.";
                            }
                        }
                    }
                }
            }

            return string.Empty;
        }

        public static AdTypeOption[] GetAdTypeOptions(
            UnityAdvertisingProviderFactoryAsset provider)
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
                        : string.Compare(
                            left.Type.Name,
                            right.Type.Name,
                            StringComparison.OrdinalIgnoreCase);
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

        public static int CountBindingsOfType(
            UnityAdvertisingProviderFactoryAsset provider,
            Type adAssetType)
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

        public static List<string> ValidateCatalog(
            AdvertisingCatalog catalog)
        {
            var errors = new List<string>();

            if (catalog == null)
            {
                errors.Add("Advertising catalog is missing.");
                return errors;
            }

            try
            {
                catalog.Validate();
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }

            ValidateAcrossCatalogs(errors);
            return errors;
        }

        public static PlacementOwner FindPlacementOwner(
            AdvertisingPlacementAsset placement)
        {
            if (placement == null)
            {
                return new PlacementOwner(
                    null,
                    null,
                    "Advertising placement is missing.");
            }

            AdvertisingCatalog ownerCatalog = null;
            AdvertisingCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog candidate = catalogs[catalogIndex];

                for (int placementIndex = 0;
                     placementIndex < candidate.Placements.Count;
                     placementIndex++)
                {
                    if (!ReferenceEquals(
                            candidate.Placements[placementIndex],
                            placement))
                    {
                        continue;
                    }

                    if (ownerCatalog != null &&
                        !ReferenceEquals(ownerCatalog, candidate))
                    {
                        return new PlacementOwner(
                            null,
                            null,
                            $"Placement '{placement.name}' is registered in multiple AdvertisingCatalog assets. Keep exactly one catalog owner.");
                    }

                    ownerCatalog = candidate;
                    break;
                }
            }

            if (ownerCatalog == null)
            {
                return new PlacementOwner(
                    null,
                    null,
                    $"Placement '{placement.name}' is not registered in an AdvertisingCatalog. Create or register it through Advertising Manager first.");
            }

            UnityAdvertisingProviderFactoryAsset ownerProvider = null;

            for (int providerIndex = 0;
                 providerIndex < ownerCatalog.Providers.Count;
                 providerIndex++)
            {
                UnityAdvertisingProviderFactoryAsset candidate =
                    ownerCatalog.Providers[providerIndex];

                if (candidate == null)
                {
                    continue;
                }

                for (int bindingIndex = 0;
                     bindingIndex < candidate.Bindings.Count;
                     bindingIndex++)
                {
                    if (!ReferenceEquals(
                            candidate.Bindings[bindingIndex]?.Placement,
                            placement))
                    {
                        continue;
                    }

                    if (ownerProvider != null &&
                        !ReferenceEquals(ownerProvider, candidate))
                    {
                        return new PlacementOwner(
                            ownerCatalog,
                            null,
                            $"Placement '{placement.PlacementKey}' is bound by multiple providers in catalog '{ownerCatalog.name}'. Keep exactly one provider owner.");
                    }

                    ownerProvider = candidate;
                    break;
                }
            }

            if (ownerProvider == null)
            {
                return new PlacementOwner(
                    ownerCatalog,
                    null,
                    $"Placement '{placement.PlacementKey}' has no provider binding in catalog '{ownerCatalog.name}'. Register it through Advertising Manager.");
            }

            return new PlacementOwner(
                ownerCatalog,
                ownerProvider,
                string.Empty);
        }

        public static string FindPlacementConflict(
            string placementKey,
            string androidAdUnitId,
            string appleAdUnitId,
            UnityAdvertisingProviderFactoryAsset provider)
        {
            AdvertisingCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog catalog = catalogs[catalogIndex];
                string path = AssetDatabase.GetAssetPath(catalog);

                for (int placementIndex = 0;
                     placementIndex < catalog.Placements.Count;
                     placementIndex++)
                {
                    AdvertisingPlacementAsset placement =
                        catalog.Placements[placementIndex];

                    if (placement != null &&
                        Matches(placement.PlacementKey, placementKey))
                    {
                        return $"Placement key '{placementKey}' already exists in '{path}'.";
                    }
                }
            }

            if (provider == null)
            {
                return "Advertising provider is missing.";
            }

            for (int index = 0; index < provider.Bindings.Count; index++)
            {
                UnityAdvertisingProviderBinding binding =
                    provider.Bindings[index];

                if (binding == null)
                {
                    continue;
                }

                if (Matches(binding.AndroidAdUnitId, androidAdUnitId))
                {
                    return $"Android Ad Unit ID '{androidAdUnitId}' is already used by provider '{provider.name}'.";
                }

                if (Matches(binding.AppleAdUnitId, appleAdUnitId))
                {
                    return $"Apple Ad Unit ID '{appleAdUnitId}' is already used by provider '{provider.name}'.";
                }
            }

            return string.Empty;
        }

        public static List<string> GetCreationBlockingErrors(
            AdvertisingCatalog catalog)
        {
            var errors = new List<string>();

            if (catalog == null)
            {
                errors.Add("Advertising catalog is missing.");
                return errors;
            }

            for (int providerIndex = 0;
                 providerIndex < catalog.Providers.Count;
                 providerIndex++)
            {
                UnityAdvertisingProviderFactoryAsset provider =
                    catalog.Providers[providerIndex];

                if (provider == null)
                {
                    errors.Add(
                        $"Advertising catalog '{catalog.name}' provider at index {providerIndex} is missing.");
                    continue;
                }

                for (int bindingIndex = 0;
                     bindingIndex < provider.Bindings.Count;
                     bindingIndex++)
                {
                    UnityAdvertisingProviderBinding binding =
                        provider.Bindings[bindingIndex];
                    AdvertisingPlacementAsset placement =
                        binding?.Placement;

                    if (placement == null)
                    {
                        errors.Add(
                            $"Provider '{provider.name}' binding at index {bindingIndex} references a missing placement asset.");
                    }
                    else if (!catalog.Contains(placement))
                    {
                        errors.Add(
                            $"Provider '{provider.name}' binds placement '{placement.name}' outside catalog '{catalog.name}'.");
                    }
                }
            }

            return errors;
        }

        public static int RepairInvalidBindings(
            AdvertisingCatalog catalog)
        {
            if (catalog == null)
            {
                return 0;
            }

            int removed = 0;

            for (int providerIndex = 0;
                 providerIndex < catalog.Providers.Count;
                 providerIndex++)
            {
                UnityAdvertisingProviderFactoryAsset provider =
                    catalog.Providers[providerIndex];

                if (provider == null)
                {
                    continue;
                }

                var serialized = new SerializedObject(provider);
                serialized.Update();
                SerializedProperty bindings =
                    serialized.FindProperty("bindings");
                bool changed = false;

                for (int bindingIndex = bindings.arraySize - 1;
                     bindingIndex >= 0;
                     bindingIndex--)
                {
                    SerializedProperty binding =
                        bindings.GetArrayElementAtIndex(bindingIndex);
                    SerializedProperty placementProperty =
                        binding.FindPropertyRelative("placement");
                    var placement = placementProperty?.objectReferenceValue
                        as AdvertisingPlacementAsset;

                    if (placement != null && catalog.Contains(placement))
                    {
                        continue;
                    }

                    if (!changed)
                    {
                        Undo.RecordObject(
                            provider,
                            "Repair Advertising Provider Bindings");
                    }

                    bindings.DeleteArrayElementAtIndex(bindingIndex);
                    removed++;
                    changed = true;
                }

                if (!changed)
                {
                    continue;
                }

                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(provider);
            }

            if (removed > 0)
            {
                AssetDatabase.SaveAssets();
                Invalidate();
            }

            return removed;
        }

        public static void Invalidate()
        {
            ScopedOptions.Clear();
            _cachedOptions = null;
            _cachedCatalogs = null;
            FilteredOptions.Clear();
            SchedulePlacementRefresh();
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
                FilteredOptions[filter] = BuildFilteredOptions(
                    _cachedOptions,
                    filter);
            }

            PendingFilters.Clear();
        }

        private static string FindProviderName(
            AdvertisingCatalog catalog,
            AdvertisingPlacementAsset placement)
        {
            for (int providerIndex = 0;
                 providerIndex < catalog.Providers.Count;
                 providerIndex++)
            {
                UnityAdvertisingProviderFactoryAsset provider =
                    catalog.Providers[providerIndex];

                if (provider == null)
                {
                    continue;
                }

                for (int bindingIndex = 0;
                     bindingIndex < provider.Bindings.Count;
                     bindingIndex++)
                {
                    if (ReferenceEquals(
                            provider.Bindings[bindingIndex]?.Placement,
                            placement))
                    {
                        AdvertisingProviderAttribute metadata =
                            AdvertisingAdMetadata.GetProvider(
                                provider.GetType());
                        return metadata?.DisplayName ?? provider.name;
                    }
                }
            }

            return "Missing Provider";
        }

        private static void ValidateAcrossCatalogs(List<string> errors)
        {
            var placementOwners =
                new Dictionary<string, string>(StringComparer.Ordinal);
            AdvertisingCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog catalog = catalogs[catalogIndex];
                string path = AssetDatabase.GetAssetPath(catalog);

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

                    string normalized = placement.PlacementKey.Trim();

                    if (placementOwners.TryGetValue(
                            normalized,
                            out string existingPath) &&
                        !string.Equals(
                            existingPath,
                            path,
                            StringComparison.Ordinal))
                    {
                        errors.Add(
                            $"Advertising placement key '{normalized}' is declared in both '{existingPath}' and '{path}'.");
                    }
                    else
                    {
                        placementOwners[normalized] = path;
                    }
                }
            }
        }

        private static bool Matches(string left, string right)
        {
            return !string.IsNullOrWhiteSpace(left) &&
                   !string.IsNullOrWhiteSpace(right) &&
                   string.Equals(
                       left.Trim(),
                       right.Trim(),
                       StringComparison.Ordinal);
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

        private readonly struct PlacementFilter :
            IEquatable<PlacementFilter>
        {
            public AdvertisingBehavior Behavior { get; }
            public string FormatKey { get; }

            public PlacementFilter(
                AdvertisingBehavior behavior,
                string formatKey)
            {
                Behavior = behavior;
                FormatKey = string.IsNullOrEmpty(formatKey)
                    ? null
                    : formatKey;
            }

            public bool Equals(PlacementFilter other)
            {
                return Behavior == other.Behavior &&
                       string.Equals(
                           FormatKey,
                           other.FormatKey,
                           StringComparison.Ordinal);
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
