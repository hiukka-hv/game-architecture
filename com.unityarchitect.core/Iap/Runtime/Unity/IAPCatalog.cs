using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// The list of products sold by the project.
    /// </summary>
    [CreateAssetMenu(
        fileName = "IAPCatalog",
        menuName = "Unity Architect/IAP/Catalog")]
    public sealed class IAPCatalog :
        ScriptableObject,
        IIAPProductCatalog
    {
        [SerializeField]
        private IAPCatalogEntry[] entries =
            Array.Empty<IAPCatalogEntry>();

        private IReadOnlyList<IAPProductDefinition> _cachedProducts;

        public IReadOnlyList<IAPCatalogEntry> Entries =>
            entries ?? Array.Empty<IAPCatalogEntry>();

        IReadOnlyList<IAPProductDefinition> IIAPProductCatalog.Products =>
            GetProducts();

        public IReadOnlyList<IAPProductDefinition> GetProducts()
        {
            Validate();

            if (_cachedProducts != null)
            {
                return _cachedProducts;
            }

            IAPProductDefinition[] products =
                new IAPProductDefinition[entries.Length];

            for (int index = 0; index < entries.Length; index++)
            {
                products[index] = entries[index].CreateDefinition();
            }

            _cachedProducts = Array.AsReadOnly(products);
            return _cachedProducts;
        }

        public bool Contains(string productId)
        {
            if (string.IsNullOrWhiteSpace(productId) || entries == null)
            {
                return false;
            }

            string normalized = productId.Trim();

            for (int index = 0; index < entries.Length; index++)
            {
                IAPCatalogEntry entry = entries[index];

                if (entry != null &&
                    string.Equals(
                        entry.Id,
                        normalized,
                        StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public void Validate()
        {
            if (entries == null || entries.Length == 0)
            {
                throw new InvalidOperationException(
                    $"IAP catalog '{name}' requires at least one product.");
            }

            HashSet<string> ids =
                new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> googleIds =
                new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> appleIds =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < entries.Length; index++)
            {
                IAPCatalogEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"IAP catalog '{name}' entry at index {index} is missing.");

                entry.Validate();

                if (!ids.Add(entry.Id))
                {
                    throw new InvalidOperationException(
                        $"IAP catalog '{name}' contains duplicate product id '{entry.Id}'.");
                }

                AddUniqueStoreId(googleIds, entry.GooglePlayId, "Google Play", entry.Id);
                AddUniqueStoreId(appleIds, entry.AppleAppStoreId, "Apple App Store", entry.Id);
            }
        }

        private void OnValidate()
        {
            _cachedProducts = null;
        }

        private static void AddUniqueStoreId(HashSet<string> ids, string value, string store, string productId)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();

            if (!ids.Add(normalized))
            {
                throw new InvalidOperationException(
                    $"IAP product '{productId}' reuses {store} id '{normalized}'.");
            }
        }
    }
}
