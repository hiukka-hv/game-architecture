using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// One product entry in the catalog.
    /// </summary>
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
}
