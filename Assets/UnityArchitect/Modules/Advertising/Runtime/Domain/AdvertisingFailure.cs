using System;

namespace UnityArchitect.Systems.Advertising
{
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
                throw new ArgumentOutOfRangeException(nameof(retryDelaySeconds));
            }

            PlacementId = string.IsNullOrWhiteSpace(placementId)
                ? string.Empty
                : AdvertisingPlacementId.Require(placementId, nameof(placementId));
            ProviderKey = AdvertisingTelemetryValue.RequireProviderKey(providerKey, nameof(providerKey));
            Stage = stage;
            ProviderErrorCode = providerErrorCode?.Trim() ?? string.Empty;
            Message = message ?? string.Empty;
            WillRetry = willRetry;
            RetryAttempt = retryAttempt;
            RetryDelaySeconds = retryDelaySeconds;
        }
    }
}
