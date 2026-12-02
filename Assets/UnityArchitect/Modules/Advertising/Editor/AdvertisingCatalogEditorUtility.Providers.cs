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

                options.Add(new ProviderTypeOption( type, provider.Key, provider.DisplayName));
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

            string registeredError = FindRegisteredProviderError(catalog, provider);

            if (!string.IsNullOrEmpty(registeredError))
            {
                return registeredError;
            }

            AdvertisingCatalog[] catalogs = LoadCatalogs();

            string otherOwnerError = FindOtherCatalogOwnerError(catalogs, catalog, provider);

            if (!string.IsNullOrEmpty(otherOwnerError))
            {
                return otherOwnerError;
            }

            var routed = new List<AdvertisingPlacementAsset>(provider.Bindings.Count);
            string bindingError = FindBindingsError(catalogs, catalog, provider, routed);

            if (!string.IsNullOrEmpty(bindingError))
            {
                return bindingError;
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

        private static string FindRegisteredProviderError(
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset provider)
        {
            for (int index = 0; index < catalog.Providers.Count; index++)
            {
                UnityAdvertisingProviderFactoryAsset registered = catalog.Providers[index];

                if (registered == null)
                {
                    return $"Catalog '{catalog.name}' has a missing provider at index {index}. " +
                           "Repair it before adding another provider.";
                }

                if (ReferenceEquals(registered, provider))
                {
                    return $"Provider '{provider.name}' is already registered in catalog '{catalog.name}'.";
                }

                if (registered.GetType() == provider.GetType())
                {
                    return $"Catalog '{catalog.name}' already contains provider type '{provider.GetType().Name}'. " +
                           "Keep one asset per concrete provider type.";
                }
            }

            return string.Empty;
        }

        private static string FindOtherCatalogOwnerError(
            AdvertisingCatalog[] catalogs,
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset provider)
        {
            for (int catalogIndex = 0; catalogIndex < catalogs.Length; catalogIndex++)
            {
                AdvertisingCatalog candidate = catalogs[catalogIndex];

                if (ReferenceEquals(candidate, catalog))
                {
                    continue;
                }

                for (int providerIndex = 0; providerIndex < candidate.Providers.Count; providerIndex++)
                {
                    if (ReferenceEquals(candidate.Providers[providerIndex], provider))
                    {
                        return $"Provider '{provider.name}' is already registered in catalog '{candidate.name}'. " +
                               "A provider asset can have only one catalog owner.";
                    }
                }
            }

            return string.Empty;
        }

        private static string FindBindingsError(
            AdvertisingCatalog[] catalogs,
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset provider,
            List<AdvertisingPlacementAsset> routed)
        {
            var adopted = new HashSet<AdvertisingPlacementAsset>();
            var adoptedKeys = new HashSet<string>(StringComparer.Ordinal);

            for (int bindingIndex = 0; bindingIndex < provider.Bindings.Count; bindingIndex++)
            {
                AdvertisingPlacementAsset placement = provider.Bindings[bindingIndex]?.Placement;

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
                    return $"Provider '{provider.name}' contains more than one placement with key " +
                           $"'{placement.PlacementKey}'.";
                }

                string ownershipError = FindAdoptionOwnershipError(catalogs, catalog, provider, placement);

                if (!string.IsNullOrEmpty(ownershipError))
                {
                    return ownershipError;
                }

                routed.Add(placement);
            }

            return string.Empty;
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

                    bool sameAsset = ReferenceEquals(existing, adoptedPlacement);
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
                            if (ReferenceEquals(provider.Bindings[bindingIndex]?.Placement, existing))
                            {
                                return $"Placement '{adoptedPlacement.PlacementKey}' is already owned by provider '{provider.name}' in catalog '{catalog.name}'.";
                            }
                        }
                    }
                }
            }

            return string.Empty;
        }

        private static string FindProviderName(AdvertisingCatalog catalog, AdvertisingPlacementAsset placement)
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
                    if (ReferenceEquals(provider.Bindings[bindingIndex]?.Placement, placement))
                    {
                        AdvertisingProviderAttribute metadata =
                            AdvertisingAdMetadata.GetProvider(provider.GetType());
                        return metadata?.DisplayName ?? provider.name;
                    }
                }
            }

            return "Missing Provider";
        }
    }
}
