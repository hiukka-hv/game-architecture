using System;

namespace UnityArchitect.Systems.Advertising
{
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
                throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported advertising show status.");
            }

            RequestId = string.IsNullOrWhiteSpace(requestId)
                ? string.Empty
                : requestId.Trim();
            PlacementId = AdvertisingPlacementId.Require(placementId, nameof(placementId));
            Status = status;
            Message = message ?? string.Empty;
        }
    }
}
