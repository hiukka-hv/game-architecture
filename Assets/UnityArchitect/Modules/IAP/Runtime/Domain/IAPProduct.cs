using System;

namespace UnityArchitect.Systems.IAP
{
    public sealed class IAPProductDefinition
    {
        public string Id { get; }
        public IAPProductType Type { get; }
        public string GooglePlayId { get; }
        public string AppleAppStoreId { get; }
        public string FallbackTitle { get; }
        public string FallbackDescription { get; }
        public decimal FallbackPrice { get; }
        public string FallbackCurrencyCode { get; }

        public IAPProductDefinition(
            string id,
            IAPProductType type,
            string googlePlayId = null,
            string appleAppStoreId = null,
            string fallbackTitle = null,
            string fallbackDescription = null,
            decimal fallbackPrice = 0m,
            string fallbackCurrencyCode = null)
        {
            Id = IAPProductId.Require(id, nameof(id));
            Type = RequireEnum(type, nameof(type));
            GooglePlayId = NormalizeOptional(googlePlayId);
            AppleAppStoreId = NormalizeOptional(appleAppStoreId);
            FallbackTitle = fallbackTitle ?? string.Empty;
            FallbackDescription = fallbackDescription ?? string.Empty;
            FallbackPrice = RequirePrice(fallbackPrice);
            FallbackCurrencyCode = NormalizeCurrency(
                fallbackCurrencyCode);
        }

        private static string NormalizeOptional(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? string.Empty
                : value.Trim();
        }

        private static decimal RequirePrice(decimal value)
        {
            if (value < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Fallback product price cannot be negative.");
            }

            return value;
        }

        private static string NormalizeCurrency(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            string normalized = value.Trim().ToUpperInvariant();

            if (normalized.Length != 3 ||
                normalized[0] < 'A' || normalized[0] > 'Z' ||
                normalized[1] < 'A' || normalized[1] > 'Z' ||
                normalized[2] < 'A' || normalized[2] > 'Z')
            {
                throw new ArgumentException(
                    "Currency code must contain exactly three ASCII letters.",
                    nameof(value));
            }

            return normalized;
        }

        private static T RequireEnum<T>(T value, string parameterName)
            where T : struct
        {
            if (!Enum.IsDefined(typeof(T), value))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    value,
                    $"Unsupported {typeof(T).Name} value.");
            }

            return value;
        }
    }

    public sealed class IAPProductSnapshot
    {
        public string Id { get; }
        public IAPProductType Type { get; }
        public IAPProductAvailability Availability { get; }
        public string Title { get; }
        public string Description { get; }
        public string LocalizedPrice { get; }
        public decimal Price { get; }
        public string CurrencyCode { get; }

        public IAPProductSnapshot(
            string id,
            IAPProductType type,
            IAPProductAvailability availability,
            string title,
            string description,
            string localizedPrice,
            decimal price,
            string currencyCode)
        {
            Id = IAPProductId.Require(id, nameof(id));
            Type = RequireEnum(type, nameof(type));
            Availability = RequireEnum(
                availability,
                nameof(availability));
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
            LocalizedPrice = localizedPrice ?? string.Empty;
            if (price < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(price),
                    "IAP product price cannot be negative.");
            }

            Price = price;
            CurrencyCode = currencyCode ?? string.Empty;
        }

        private static T RequireEnum<T>(T value, string parameterName)
            where T : struct
        {
            if (!Enum.IsDefined(typeof(T), value))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    value,
                    $"Unsupported {typeof(T).Name} value.");
            }

            return value;
        }
    }

    public static class IAPProductId
    {
        public static string Require(
            string value,
            string parameterName = "productId")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "IAP product id cannot be empty.",
                    parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException(
                        "IAP product id cannot contain whitespace.",
                        parameterName);
                }
            }

            return normalized;
        }
    }
}
