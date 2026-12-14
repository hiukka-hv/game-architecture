using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingRevenue
    {
        public string PlacementId { get; }
        public string FormatKey { get; }
        public AdvertisingBehavior Behavior { get; }
        public string ProviderKey { get; }
        public string Network { get; }
        public decimal Value { get; }
        public string CurrencyCode { get; }
        public AdvertisingRevenuePrecision Precision { get; }

        public AdvertisingRevenue(
            string placementId,
            string formatKey,
            AdvertisingBehavior behavior,
            string providerKey,
            string network,
            decimal value,
            string currencyCode,
            AdvertisingRevenuePrecision precision =
                AdvertisingRevenuePrecision.Unknown)
        {
            if (value < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Advertising revenue cannot be negative.");
            }

            PlacementId = AdvertisingPlacementId.Require(placementId, nameof(placementId));

            FormatKey = AdvertisingFormatDescriptor.RequireKey(formatKey, nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            if (!Enum.IsDefined(typeof(AdvertisingRevenuePrecision), precision))
            {
                throw new ArgumentOutOfRangeException(nameof(precision));
            }

            Behavior = behavior;
            ProviderKey = AdvertisingTelemetryValue.RequireProviderKey(providerKey, nameof(providerKey));
            Network = network ?? string.Empty;
            Value = value;
            CurrencyCode = NormalizeCurrency(currencyCode);
            Precision = precision;
        }

        private static string NormalizeCurrency(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            string normalized = value.Trim().ToUpperInvariant();

            if (normalized.Length != 3)
            {
                throw new ArgumentException(
                    "Advertising revenue currency must contain three ASCII letters.",
                    nameof(value));
            }

            for (int index = 0; index < normalized.Length; index++)
            {
                char character = normalized[index];

                if (character < 'A' || character > 'Z')
                {
                    throw new ArgumentException(
                        "Advertising revenue currency must contain three ASCII letters.",
                        nameof(value));
                }
            }

            return normalized;
        }
    }
}
