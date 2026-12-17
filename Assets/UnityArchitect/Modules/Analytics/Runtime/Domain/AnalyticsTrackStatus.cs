namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Outcome of tracking one event.
    /// </summary>
    public enum AnalyticsTrackStatus
    {
        /// <summary>The event was queued for delivery.</summary>
        Accepted = 0,
        /// <summary>Collection is off, so the event was discarded.</summary>
        DroppedCollectionDisabled = 1,
        /// <summary>The queue is full, so the event was discarded.</summary>
        /// <summary>The service was disposed, so the event was discarded; tracking during shutdown never throws.</summary>
        DroppedDisposed = 2,

        DroppedQueueFull = 3,

        /// <summary>The options list the event as not sent, so it was discarded on purpose.</summary>
        DroppedNotSent = 4
    }
}
