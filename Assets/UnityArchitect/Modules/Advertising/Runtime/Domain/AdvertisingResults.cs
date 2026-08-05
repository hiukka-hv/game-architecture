using System;

namespace UnityArchitect.Systems.Advertising
{
    public readonly struct AdvertisingAccessDecision
    {
        public bool Allowed { get; }
        public string Reason { get; }

        public AdvertisingAccessDecision(bool allowed, string reason = null)
        {
            Allowed = allowed;
            Reason = reason ?? string.Empty;
        }

        public static AdvertisingAccessDecision Allow()
        {
            return new AdvertisingAccessDecision(true);
        }

        public static AdvertisingAccessDecision Block(string reason)
        {
            return new AdvertisingAccessDecision(false, reason);
        }
    }

    public sealed class AdvertisingShowRequest
    {
        public string RequestId { get; }
        public string PlacementId { get; }

        public AdvertisingShowRequest(string requestId, string placementId)
        {
            if (string.IsNullOrWhiteSpace(requestId))
            {
                throw new ArgumentException(
                    "Advertising request id cannot be empty.",
                    nameof(requestId));
            }

            RequestId = requestId.Trim();
            PlacementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));
        }
    }

    public sealed class AdvertisingShowResult
    {
        public string RequestId { get; }
        public string PlacementId { get; }
        public AdvertisingShowStatus Status { get; }
        public string Message { get; }

        public bool Succeeded =>
            Status == AdvertisingShowStatus.Completed ||
            Status == AdvertisingShowStatus.RewardEarned;

        public bool RewardEarned =>
            Status == AdvertisingShowStatus.RewardEarned;

        public AdvertisingShowResult(
            string requestId,
            string placementId,
            AdvertisingShowStatus status,
            string message = null)
        {
            if (!Enum.IsDefined(typeof(AdvertisingShowStatus), status))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(status),
                    status,
                    "Unsupported advertising show status.");
            }

            RequestId = string.IsNullOrWhiteSpace(requestId)
                ? string.Empty
                : requestId.Trim();
            PlacementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));
            Status = status;
            Message = message ?? string.Empty;
        }
    }

    public sealed class AdvertisingOperationResult
    {
        public string PlacementId { get; }
        public AdvertisingOperationStatus Status { get; }
        public string Message { get; }

        public bool Succeeded =>
            Status == AdvertisingOperationStatus.Completed;

        public AdvertisingOperationResult(
            string placementId,
            AdvertisingOperationStatus status,
            string message = null)
        {
            if (!Enum.IsDefined(typeof(AdvertisingOperationStatus), status))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(status),
                    status,
                    "Unsupported advertising operation status.");
            }

            PlacementId = string.IsNullOrWhiteSpace(placementId)
                ? string.Empty
                : AdvertisingPlacementId.Require(
                    placementId,
                    nameof(placementId));
            Status = status;
            Message = message ?? string.Empty;
        }
    }

    public sealed class AdvertisingImpression
    {
        public string PlacementId { get; }
        public AdvertisingFormat Format { get; }
        public string Network { get; }

        public AdvertisingImpression(
            string placementId,
            AdvertisingFormat format,
            string network)
        {
            PlacementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));

            if (!Enum.IsDefined(typeof(AdvertisingFormat), format))
            {
                throw new ArgumentOutOfRangeException(nameof(format));
            }

            Format = format;
            Network = network ?? string.Empty;
        }
    }

    public sealed class AdvertisingRevenue
    {
        public string PlacementId { get; }
        public AdvertisingFormat Format { get; }
        public string Network { get; }
        public decimal Value { get; }
        public string CurrencyCode { get; }

        public AdvertisingRevenue(
            string placementId,
            AdvertisingFormat format,
            string network,
            decimal value,
            string currencyCode)
        {
            if (value < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Advertising revenue cannot be negative.");
            }

            PlacementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));

            if (!Enum.IsDefined(typeof(AdvertisingFormat), format))
            {
                throw new ArgumentOutOfRangeException(nameof(format));
            }

            Format = format;
            Network = network ?? string.Empty;
            Value = value;
            CurrencyCode = NormalizeCurrency(currencyCode);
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
