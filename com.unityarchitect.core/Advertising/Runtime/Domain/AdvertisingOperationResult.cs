using System;

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingOperationResult
    {
        public string PlacementId { get; }
        public AdvertisingOperationStatus Status { get; }
        public string Message { get; }

        public bool Succeeded =>
            Status == AdvertisingOperationStatus.Completed;

        public AdvertisingOperationResult(string placementId, AdvertisingOperationStatus status, string message = null)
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
                : AdvertisingPlacementId.Require(placementId, nameof(placementId));
            Status = status;
            Message = message ?? string.Empty;
        }
    }
}
