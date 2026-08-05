using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    [Serializable]
    public sealed class IAPCatalogEntry
    {
        [SerializeField]
        private string id;

        [SerializeField]
        private IAPProductType productType;

        [SerializeField]
        private string googlePlayId;

        [SerializeField]
        private string appleAppStoreId;

        [Header("Editor and offline fallback")]
        [SerializeField]
        private string fallbackTitle;

        [SerializeField, TextArea]
        private string fallbackDescription;

        [SerializeField, Min(0f)]
        private double fallbackPrice;

        [SerializeField]
        private string fallbackCurrencyCode = "USD";

        public string Id => id;
        public IAPProductType ProductType => productType;
        public string GooglePlayId => googlePlayId;
        public string AppleAppStoreId => appleAppStoreId;
        public string FallbackTitle => fallbackTitle;
        public string FallbackDescription => fallbackDescription;
        public double FallbackPrice => fallbackPrice;
        public string FallbackCurrencyCode => fallbackCurrencyCode;

        internal IAPProductDefinition CreateDefinition()
        {
            Validate();

            return new IAPProductDefinition(
                id,
                productType,
                googlePlayId,
                appleAppStoreId,
                fallbackTitle,
                fallbackDescription,
                Convert.ToDecimal(fallbackPrice),
                fallbackCurrencyCode);
        }

        internal void Validate()
        {
            IAPProductId.Require(id, nameof(id));

            if (!Enum.IsDefined(typeof(IAPProductType), productType))
            {
                throw new InvalidOperationException(
                    $"IAP product '{id}' has an unsupported product type.");
            }

            if (double.IsNaN(fallbackPrice) ||
                double.IsInfinity(fallbackPrice) ||
                fallbackPrice < 0d ||
                fallbackPrice > (double)decimal.MaxValue)
            {
                throw new InvalidOperationException(
                    $"IAP product '{id}' fallback price must be finite and non-negative.");
            }

            string currency = fallbackCurrencyCode?.Trim();

            if (!string.IsNullOrEmpty(currency) &&
                (currency.Length != 3 ||
                 !IsAsciiLetter(currency[0]) ||
                 !IsAsciiLetter(currency[1]) ||
                 !IsAsciiLetter(currency[2])))
            {
                throw new InvalidOperationException(
                    $"IAP product '{id}' currency code must contain exactly three ASCII letters.");
            }
        }

        private static bool IsAsciiLetter(char value)
        {
            return value >= 'A' && value <= 'Z' ||
                   value >= 'a' && value <= 'z';
        }
    }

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

                AddUniqueStoreId(
                    googleIds,
                    entry.GooglePlayId,
                    "Google Play",
                    entry.Id);
                AddUniqueStoreId(
                    appleIds,
                    entry.AppleAppStoreId,
                    "Apple App Store",
                    entry.Id);
            }
        }

        private void OnValidate()
        {
            _cachedProducts = null;
        }

        private static void AddUniqueStoreId(
            HashSet<string> ids,
            string value,
            string store,
            string productId)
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
