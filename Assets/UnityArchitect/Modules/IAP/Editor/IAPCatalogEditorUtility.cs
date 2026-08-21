using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    internal static class IAPCatalogEditorUtility
    {
        internal readonly struct ProductOption
        {
            public string Id { get; }
            public string Label { get; }

            public ProductOption(string id, string label)
            {
                Id = id;
                Label = label;
            }
        }

        private static ProductOption[] _cachedOptions;
        private static IAPCatalog[] _cachedCatalogs;

        static IAPCatalogEditorUtility()
        {
            EditorApplication.projectChanged += Invalidate;
        }

        public static ProductOption[] GetProductOptions()
        {
            if (_cachedOptions != null)
            {
                return _cachedOptions;
            }

            List<ProductOption> options = new List<ProductOption>();
            IAPCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                IAPCatalog catalog = catalogs[catalogIndex];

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
                    IAPCatalogEntry entry = catalog.Entries[entryIndex];

                    if (entry == null ||
                        string.IsNullOrWhiteSpace(entry.Id))
                    {
                        continue;
                    }

                    string title = string.IsNullOrWhiteSpace(
                        entry.FallbackTitle)
                            ? entry.Id
                            : entry.FallbackTitle.Trim();
                    options.Add(
                        new ProductOption(
                            entry.Id,
                            $"{title} ({entry.Id}) — {catalog.name}"));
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

        public static List<string> ValidateCatalog(IAPCatalog catalog)
        {
            List<string> errors = new List<string>();

            if (catalog == null)
            {
                errors.Add("IAP catalog is missing.");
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

            Dictionary<string, string> productOwners =
                new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> googleOwners =
                new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> appleOwners =
                new Dictionary<string, string>(StringComparer.Ordinal);
            IAPCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                IAPCatalog candidate = catalogs[catalogIndex];
                string path = AssetDatabase.GetAssetPath(candidate);

                for (int entryIndex = 0;
                     entryIndex < candidate.Entries.Count;
                     entryIndex++)
                {
                    IAPCatalogEntry entry = candidate.Entries[entryIndex];

                    if (entry == null ||
                        string.IsNullOrWhiteSpace(entry.Id))
                    {
                        continue;
                    }

                    AddCrossCatalogError(
                        productOwners,
                        entry.Id,
                        "product id",
                        path,
                        errors);
                    AddCrossCatalogError(
                        googleOwners,
                        entry.GooglePlayId,
                        "Google Play id",
                        path,
                        errors);
                    AddCrossCatalogError(
                        appleOwners,
                        entry.AppleAppStoreId,
                        "Apple App Store id",
                        path,
                        errors);
                }
            }

            return errors;
        }

        public static void Invalidate()
        {
            _cachedOptions = null;
            _cachedCatalogs = null;
        }

        public static string FindProductConflict(
            string productId,
            string googlePlayId,
            string appleAppStoreId)
        {
            IAPCatalog[] catalogs = LoadCatalogs();

            for (int catalogIndex = 0;
                 catalogIndex < catalogs.Length;
                 catalogIndex++)
            {
                IAPCatalog catalog = catalogs[catalogIndex];
                string path = AssetDatabase.GetAssetPath(catalog);

                for (int entryIndex = 0;
                     entryIndex < catalog.Entries.Count;
                     entryIndex++)
                {
                    IAPCatalogEntry entry = catalog.Entries[entryIndex];

                    if (entry == null)
                    {
                        continue;
                    }

                    if (Matches(entry.Id, productId))
                    {
                        return
                            $"Product id '{productId}' already exists in " +
                            $"'{path}'.";
                    }

                    if (Matches(entry.GooglePlayId, googlePlayId))
                    {
                        return
                            $"Google Play id '{googlePlayId}' already exists " +
                            $"in '{path}'.";
                    }

                    if (Matches(
                            entry.AppleAppStoreId,
                            appleAppStoreId))
                    {
                        return
                            $"Apple App Store id '{appleAppStoreId}' already " +
                            $"exists in '{path}'.";
                    }
                }
            }

            return string.Empty;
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
                    $"IAP {label} '{normalized}' is declared in both " +
                    $"'{existingPath}' and '{path}'.");
                return;
            }

            owners[normalized] = path;
        }

        private static IAPCatalog[] LoadCatalogs()
        {
            if (_cachedCatalogs != null)
            {
                return _cachedCatalogs;
            }

            string[] guids = AssetDatabase.FindAssets("t:IAPCatalog");
            List<IAPCatalog> catalogs =
                new List<IAPCatalog>(guids.Length);

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                IAPCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<IAPCatalog>(path);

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
