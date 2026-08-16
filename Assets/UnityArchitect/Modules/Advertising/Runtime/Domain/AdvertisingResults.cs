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
        public string FormatKey { get; }
        public AdvertisingBehavior Behavior { get; }
        public string ProviderKey { get; }
        public string Network { get; }

        public AdvertisingImpression(
            string placementId,
            string formatKey,
            AdvertisingBehavior behavior,
            string providerKey,
            string network)
        {
            PlacementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));

            FormatKey = AdvertisingFormatDescriptor.RequireKey(
                formatKey,
                nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            Behavior = behavior;
            ProviderKey = AdvertisingTelemetryValue.RequireProviderKey(
                providerKey,
                nameof(providerKey));
            Network = network ?? string.Empty;
        }
    }

    public sealed class AdvertisingClick
    {
        public string PlacementId { get; }
        public string FormatKey { get; }
        public AdvertisingBehavior Behavior { get; }
        public string ProviderKey { get; }
        public string Network { get; }

        public AdvertisingClick(
            string placementId,
            string formatKey,
            AdvertisingBehavior behavior,
            string providerKey,
            string network)
        {
            PlacementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));
            FormatKey = AdvertisingFormatDescriptor.RequireKey(
                formatKey,
                nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            Behavior = behavior;
            ProviderKey = AdvertisingTelemetryValue.RequireProviderKey(
                providerKey,
                nameof(providerKey));
            Network = network ?? string.Empty;
        }
    }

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
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Advertising revenue cannot be negative.");
            }

            PlacementId = AdvertisingPlacementId.Require(
                placementId,
                nameof(placementId));

            FormatKey = AdvertisingFormatDescriptor.RequireKey(
                formatKey,
                nameof(formatKey));

            if (!Enum.IsDefined(typeof(AdvertisingBehavior), behavior))
            {
                throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            if (!Enum.IsDefined(
                    typeof(AdvertisingRevenuePrecision),
                    precision))
            {
                throw new ArgumentOutOfRangeException(nameof(precision));
            }

            Behavior = behavior;
            ProviderKey = AdvertisingTelemetryValue.RequireProviderKey(
                providerKey,
                nameof(providerKey));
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

    public sealed class AdvertisingFailure
    {
        public string PlacementId { get; }
        public string ProviderKey { get; }
        public AdvertisingFailureStage Stage { get; }
        public string ProviderErrorCode { get; }
        public string Message { get; }
        public bool WillRetry { get; }
        public int RetryAttempt { get; }
        public double RetryDelaySeconds { get; }

        public AdvertisingFailure(
            string placementId,
            string providerKey,
            AdvertisingFailureStage stage,
            string providerErrorCode,
            string message,
            bool willRetry = false,
            int retryAttempt = 0,
            double retryDelaySeconds = 0d)
        {
            if (!Enum.IsDefined(typeof(AdvertisingFailureStage), stage))
            {
                throw new ArgumentOutOfRangeException(nameof(stage));
            }

            if (retryAttempt < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(retryAttempt));
            }

            if (double.IsNaN(retryDelaySeconds) ||
                double.IsInfinity(retryDelaySeconds) ||
                retryDelaySeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(retryDelaySeconds));
            }

            PlacementId = string.IsNullOrWhiteSpace(placementId)
                ? string.Empty
                : AdvertisingPlacementId.Require(
                    placementId,
                    nameof(placementId));
            ProviderKey = AdvertisingTelemetryValue.RequireProviderKey(
                providerKey,
                nameof(providerKey));
            Stage = stage;
            ProviderErrorCode = providerErrorCode?.Trim() ?? string.Empty;
            Message = message ?? string.Empty;
            WillRetry = willRetry;
            RetryAttempt = retryAttempt;
            RetryDelaySeconds = retryDelaySeconds;
        }
    }

    internal static class AdvertisingTelemetryValue
    {
        public static string RequireProviderKey(
            string value,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Advertising provider key cannot be empty.",
                    parameterName);
            }

            return value.Trim();
        }
    }
}
