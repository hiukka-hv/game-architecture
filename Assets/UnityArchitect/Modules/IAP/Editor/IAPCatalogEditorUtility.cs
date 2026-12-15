using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [InitializeOnLoad]
    internal static class IAPCatalogEditorUtility
    {
        private const double RefreshDebounceSeconds = 0.15d;
        internal readonly struct ProductOption
        {
            public string Id { get; }
            public string Label { get; }
            public string Detail { get; }
            public string Tooltip { get; }
            public int MatchCount { get; }
            public IAPCatalog Catalog { get; }

            public ProductOption(
                string id,
                string label,
                string detail,
                string tooltip,
                int matchCount = 1,
                IAPCatalog catalog = null)
            {
                Id = id;
                Label = label;
                Detail = detail;
                Tooltip = tooltip;
                MatchCount = matchCount;
                Catalog = catalog;
            }

            public ProductOption WithMatchCount(int matchCount)
            {
                return new ProductOption(
                    Id,
                    Label,
                    Detail,
                    Tooltip,
                    matchCount,
                    Catalog);
            }
        }

        private static ProductOption[] _cachedOptions;
        private static IAPCatalog[] _cachedCatalogs;
        private static bool _optionRefreshScheduled;
        private static double _optionRefreshDueTime;

        internal static int ProductDiscoveryCount { get; private set; }

        static IAPCatalogEditorUtility()
        {
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            ScheduleOptionRefresh();
        }

        private static readonly Dictionary<IAPCatalog, ProductOption[]> ScopedOptions =
            new Dictionary<IAPCatalog, ProductOption[]>();

        internal static ProductOption[] ScopeOptions(IAPCatalog catalog, ProductOption[] source)
        {
            if (catalog == null)
            {
                return Array.Empty<ProductOption>();
            }

            if (ScopedOptions.TryGetValue(catalog, out ProductOption[] cached))
            {
                return cached;
            }

            List<ProductOption> selected = new List<ProductOption>();
            foreach (ProductOption option in source)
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

        public static ProductOption[] GetProductOptions()
        {
            if (_cachedOptions != null)
            {
                return _cachedOptions;
            }

            RefreshProductOptions();
            return _cachedOptions;
        }

        internal static bool TryGetCachedProductOptions(
            out ProductOption[] options)
        {
            options = _cachedOptions;
            if (options != null)
            {
                return true;
            }

            if (!_optionRefreshScheduled)
            {
                ScheduleOptionRefresh();
            }
            options = Array.Empty<ProductOption>();
            return false;
        }

        internal static ProductOption[] GetCatalogOptions(IAPCatalog catalog)
        {
            return catalog == null ? Array.Empty<ProductOption>() : BuildProductOptions(new[] { catalog });
        }

        private static ProductOption[] BuildProductOptions(IAPCatalog[] catalogs)
        {
            List<ProductOption> options = new List<ProductOption>();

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
                    string typeName = ObjectNames.NicifyVariableName(
                        entry.ProductType.ToString());
                    string detail =
                        $"{title} · {typeName} · {catalog.name}";
                    options.Add(
                        new ProductOption(
                            entry.Id,
                            $"{entry.Id} — {title} — {catalog.name}",
                            detail,
                            $"{entry.Id}\nTitle: {title}\nType: {typeName}\n" +
                            $"Catalog: {catalog.name}", catalog: catalog));
                }
            }

            options.Sort(
                (left, right) =>
                {
                    int byId = string.Compare(
                        left.Id,
                        right.Id,
                        StringComparison.OrdinalIgnoreCase);
                    return byId != 0
                        ? byId
                        : string.Compare(
                            left.Label,
                            right.Label,
                            StringComparison.OrdinalIgnoreCase);
                });
            return CreateSnapshot(options);
        }

        private static void RefreshProductOptions()
        {
            if (_optionRefreshScheduled)
            {
                EditorApplication.update -=
                    RefreshProductOptionsWhenIdle;
                _optionRefreshScheduled = false;
            }

            _cachedOptions = BuildProductOptions(LoadCatalogs());
            ProductDiscoveryCount++;
        }

        private static ProductOption[] CreateSnapshot(
            List<ProductOption> options)
        {
            var matchCounts = new Dictionary<string, int>(
                StringComparer.Ordinal);
            for (int index = 0; index < options.Count; index++)
            {
                string id = options[index].Id;
                matchCounts.TryGetValue(id, out int count);
                matchCounts[id] = count + 1;
            }

            var snapshot = new ProductOption[options.Count];
            for (int index = 0; index < options.Count; index++)
            {
                ProductOption option = options[index];
                snapshot[index] = option.WithMatchCount(
                    matchCounts[option.Id]);
            }

            return snapshot;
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
            ScopedOptions.Clear();
            _cachedOptions = null;
            _cachedCatalogs = null;
            ScheduleOptionRefresh();
        }

        private static void ScheduleOptionRefresh()
        {
            _optionRefreshDueTime =
                EditorApplication.timeSinceStartup +
                RefreshDebounceSeconds;
            EditorApplication.update -= RefreshProductOptionsWhenIdle;
            _optionRefreshScheduled = true;
            EditorApplication.update += RefreshProductOptionsWhenIdle;
        }

        private static void RefreshProductOptionsWhenIdle()
        {
            if (EditorApplication.timeSinceStartup <
                _optionRefreshDueTime)
            {
                return;
            }

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                _optionRefreshDueTime =
                    EditorApplication.timeSinceStartup +
                    RefreshDebounceSeconds;
                return;
            }

            EditorApplication.update -= RefreshProductOptionsWhenIdle;
            _optionRefreshScheduled = false;
            RefreshProductOptions();
            InternalEditorUtility.RepaintAllViews();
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

            IAPProjectAssets.DropPackageSamples(catalogs);

            _cachedCatalogs = catalogs.ToArray();
            return _cachedCatalogs;
        }
    }
}
