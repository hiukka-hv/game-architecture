using System;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Immutable view of the analytics service state, queue and delivery counters.
    /// </summary>
    public sealed class AnalyticsServiceSnapshot
    {
        public AnalyticsServiceState State { get; }
        public bool IsInitialized { get; }
        public bool CollectionEnabled { get; }
        public bool IsFlushing { get; }
        public int PendingEventCount { get; }
        public int PendingUserPropertyCount { get; }
        public long SentEventCount { get; }
        public long DroppedEventCount { get; }
        public string LastError { get; }

        public AnalyticsServiceSnapshot(
            AnalyticsServiceState state,
            bool isInitialized,
            bool collectionEnabled,
            bool isFlushing,
            int pendingEventCount,
            int pendingUserPropertyCount,
            long sentEventCount,
            long droppedEventCount,
            string lastError = null)
        {
            if (!Enum.IsDefined(typeof(AnalyticsServiceState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            if (pendingEventCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pendingEventCount));
            }

            if (pendingUserPropertyCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pendingUserPropertyCount));
            }

            if (droppedEventCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(droppedEventCount));
            }

            if (sentEventCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sentEventCount));
            }

            State = state;
            IsInitialized = isInitialized;
            CollectionEnabled = collectionEnabled;
            IsFlushing = isFlushing;
            PendingEventCount = pendingEventCount;
            PendingUserPropertyCount = pendingUserPropertyCount;
            SentEventCount = sentEventCount;
            DroppedEventCount = droppedEventCount;
            LastError = lastError ?? string.Empty;
        }
    }
}
