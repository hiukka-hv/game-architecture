using System;

namespace UnityArchitect.Systems.Analytics
{
    public sealed class AnalyticsServiceSnapshot
    {
        public AnalyticsServiceState State { get; }
        public bool CollectionEnabled { get; }
        public int PendingEventCount { get; }
        public long DroppedEventCount { get; }
        public string LastError { get; }

        public AnalyticsServiceSnapshot(
            AnalyticsServiceState state,
            bool collectionEnabled,
            int pendingEventCount,
            long droppedEventCount,
            string lastError = null)
        {
            if (!Enum.IsDefined(typeof(AnalyticsServiceState), state))
            {
                throw new ArgumentOutOfRangeException(nameof(state));
            }

            if (pendingEventCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pendingEventCount));
            }

            if (droppedEventCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(droppedEventCount));
            }

            State = state;
            CollectionEnabled = collectionEnabled;
            PendingEventCount = pendingEventCount;
            DroppedEventCount = droppedEventCount;
            LastError = lastError ?? string.Empty;
        }
    }
}
