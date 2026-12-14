namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Observes every tracked event and its outcome for diagnostics. Failures here never affect delivery.
    /// </summary>
    public interface IAnalyticsEventObserver
    {
        /// <summary>Called after the event was accepted or dropped.</summary>
        void Observe(AnalyticsEvent analyticsEvent, AnalyticsTrackResult result);
    }
}
