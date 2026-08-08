using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    internal static class AdvertisingCatalogEditorUtility
    {
        internal readonly struct PlacementOption
        {
            public string Id { get; }
            public string Label { get; }

            public PlacementOption(string id, string label)
            {
                Id = id;
                Label = label;
            }
        }

        private static PlacementOption[] _cachedOptions;

        static AdvertisingCatalogEditorUtility()
        {
            EditorApplication.projectChanged += Invalidate;
        }

        public static PlacementOption[] GetPlacementOptions()
        {
            if (_cachedOptions != null)
            {
                return _cachedOptions;
            }

            var options = new List<PlacementOption>();
            AdvertisingCatalog[] catalogs = LoadCatalogs();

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
                        string.IsNullOrWhiteSpace(placement.Id))
                    {
                        continue;
                    }

                    string provider = placement.ProviderFactory == null
                        ? "Missing Provider"
                        : placement.ProviderFactory.name;
                    options.Add(
                        new PlacementOption(
                            placement.Id,
                            $"{placement.Id} ({placement.Format}, {provider}) — {catalog.name}"));
                }
            }

            options.Sort(
                (left, right) =>
                    string.Compare(
                        left.Label,
                        right.Label,
                        StringComparison.OrdinalIgnoreCase));
            _cachedOptions = options.ToArray();
            return _cachedOptions;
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

        public static string FindPlacementConflict(
            string placementId,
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

                    if (placement == null)
                    {
                        continue;
                    }

                    if (Matches(placement.Id, placementId))
                    {
                        return $"Placement id '{placementId}' already exists in '{path}'.";
                    }

                    if (!ReferenceEquals(placement.ProviderFactory, provider))
                    {
                        continue;
                    }

                    if (Matches(
                            placement.AndroidAdUnitId,
                            androidAdUnitId))
                    {
                        return $"Android ad unit id '{androidAdUnitId}' already exists for provider '{provider?.name}' in '{path}'.";
                    }

                    if (Matches(
                            placement.AppleAdUnitId,
                            appleAdUnitId))
                    {
                        return $"Apple ad unit id '{appleAdUnitId}' already exists for provider '{provider?.name}' in '{path}'.";
                    }
                }
            }

            return string.Empty;
        }

        public static void Invalidate()
        {
            _cachedOptions = null;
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
                        string.IsNullOrWhiteSpace(placement.Id))
                    {
                        continue;
                    }

                    string normalized = placement.Id.Trim();

                    if (placementOwners.TryGetValue(
                            normalized,
                            out string existingPath) &&
                        !string.Equals(
                            existingPath,
                            path,
                            StringComparison.Ordinal))
                    {
                        errors.Add(
                            $"Advertising placement id '{normalized}' is declared in both '{existingPath}' and '{path}'.");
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

            return catalogs.ToArray();
        }
    }
}
