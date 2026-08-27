using System;

namespace UnityArchitect.Systems.Analytics
{
    public readonly struct AnalyticsTrackResult
    {
        public AnalyticsTrackStatus Status { get; }
        public int PendingEventCount { get; }

        public bool Accepted => Status == AnalyticsTrackStatus.Accepted;

        public AnalyticsTrackResult(
            AnalyticsTrackStatus status,
            int pendingEventCount)
        {
            if (!Enum.IsDefined(typeof(AnalyticsTrackStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status));
            }

            if (pendingEventCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pendingEventCount));
            }

            Status = status;
            PendingEventCount = pendingEventCount;
        }
    }
}
