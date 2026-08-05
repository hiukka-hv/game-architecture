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

                try
                {
                    catalog.Validate();
                }
                catch
                {
                    continue;
                }

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    AdvertisingPlacementEntry entry =
                        catalog.Entries[entryIndex];

                    if (entry == null ||
                        string.IsNullOrWhiteSpace(entry.Id))
                    {
                        continue;
                    }

                    options.Add(
                        new PlacementOption(
                            entry.Id,
                            $"{entry.Id} ({entry.Format}) — {catalog.name}"));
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
            string appleAdUnitId)
        {
            AdvertisingCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog catalog = catalogs[catalogIndex];
                string path = AssetDatabase.GetAssetPath(catalog);

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    AdvertisingPlacementEntry entry =
                        catalog.Entries[entryIndex];

                    if (entry == null)
                    {
                        continue;
                    }

                    if (Matches(entry.Id, placementId))
                    {
                        return $"Placement id '{placementId}' already exists in '{path}'.";
                    }

                    if (Matches(
                            entry.AndroidAdUnitId,
                            androidAdUnitId))
                    {
                        return $"Android ad unit id '{androidAdUnitId}' already exists in '{path}'.";
                    }

                    if (Matches(entry.AppleAdUnitId, appleAdUnitId))
                    {
                        return $"Apple ad unit id '{appleAdUnitId}' already exists in '{path}'.";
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
            var androidOwners =
                new Dictionary<string, string>(StringComparer.Ordinal);
            var appleOwners =
                new Dictionary<string, string>(StringComparer.Ordinal);
            AdvertisingCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                AdvertisingCatalog catalog = catalogs[catalogIndex];
                string path = AssetDatabase.GetAssetPath(catalog);

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    AdvertisingPlacementEntry entry =
                        catalog.Entries[entryIndex];

                    if (entry == null)
                    {
                        continue;
                    }

                    AddCrossCatalogError(
                        placementOwners,
                        entry.Id,
                        "placement id",
                        path,
                        errors);
                    AddCrossCatalogError(
                        androidOwners,
                        entry.AndroidAdUnitId,
                        "Android ad unit id",
                        path,
                        errors);
                    AddCrossCatalogError(
                        appleOwners,
                        entry.AppleAdUnitId,
                        "Apple ad unit id",
                        path,
                        errors);
                }
            }
        }

        private static void AddCrossCatalogError(
            Dictionary<string, string> owners,
            string value,
            string label,
            string path,
            List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();

            if (owners.TryGetValue(
                    normalized,
                    out string existingPath) &&
                !string.Equals(
                    existingPath,
                    path,
                    StringComparison.Ordinal))
            {
                errors.Add(
                    $"Advertising {label} '{normalized}' is declared in both '{existingPath}' and '{path}'.");
                return;
            }

            owners[normalized] = path;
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
            string[] guids =
                AssetDatabase.FindAssets("t:AdvertisingCatalog");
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
