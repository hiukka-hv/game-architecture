using System;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Result of tracking an event: its status and how many events are queued afterwards.
    /// </summary>
    public readonly struct AnalyticsTrackResult
    {
        /// <summary>Gets what happened to the event.</summary>
        public AnalyticsTrackStatus Status { get; }
        /// <summary>Gets the queue length after the call.</summary>
        public int PendingEventCount { get; }

        /// <summary>Gets whether the event was queued.</summary>
        public bool Accepted => Status == AnalyticsTrackStatus.Accepted;

        public AnalyticsTrackResult(AnalyticsTrackStatus status, int pendingEventCount)
        {
            if (!Enum.IsDefined(typeof(AnalyticsTrackStatus), status))
            {
                throw new ArgumentOutOfRangeException(nameof(status));
            }

            if (pendingEventCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pendingEventCount));
            }

            Status = status;
            PendingEventCount = pendingEventCount;
        }
    }
}
