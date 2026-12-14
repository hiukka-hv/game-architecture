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
        public static List<string> ValidateCatalog(AdvertisingCatalog catalog)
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

        public static PlacementOwner FindPlacementOwner(AdvertisingPlacementAsset placement)
        {
            if (placement == null)
            {
                return new PlacementOwner(null, null, "Advertising placement is missing.");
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
                    if (!ReferenceEquals(candidate.Placements[placementIndex], placement))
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
                    if (!ReferenceEquals(candidate.Bindings[bindingIndex]?.Placement, placement))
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

            return new PlacementOwner(ownerCatalog, ownerProvider, string.Empty);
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

        public static List<string> GetCreationBlockingErrors(AdvertisingCatalog catalog)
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

        public static int RepairInvalidBindings(AdvertisingCatalog catalog)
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
                        Undo.RecordObject(provider, "Repair Advertising Provider Bindings");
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
    }
}
