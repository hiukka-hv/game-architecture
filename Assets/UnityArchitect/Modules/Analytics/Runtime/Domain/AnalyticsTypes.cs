using System;

namespace UnityArchitect.Systems.Analytics
{
    public enum AnalyticsServiceState
    {
        Uninitialized = 0,
        Initializing = 1,
        Ready = 2,
        Degraded = 3,
        Failed = 4,
        Disposed = 5
    }

    public enum AnalyticsTrackStatus
    {
        Accepted = 0,
        DroppedCollectionDisabled = 1,
        DroppedNotReady = 2,
        DroppedQueueFull = 3
    }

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
