using System;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Product details as reported by the store, including availability and price text.
    /// </summary>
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
            Availability = RequireEnum(availability, nameof(availability));
            Title = title ?? string.Empty;
            Description = description ?? string.Empty;
            LocalizedPrice = localizedPrice ?? string.Empty;
            if (price < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(price), "IAP product price cannot be negative.");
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
}
