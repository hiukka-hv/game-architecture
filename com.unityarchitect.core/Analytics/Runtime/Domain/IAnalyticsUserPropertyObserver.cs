namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Observes every user property change the service queues for the provider, for diagnostics. Called on the thread
    /// that changed the property, outside the service lock. Failures here never affect delivery.
    /// </summary>
    public interface IAnalyticsUserPropertyObserver
    {
        /// <summary>Called after a set or clear changed the stored value.</summary>
        void Observe(AnalyticsUserProperty property);
    }
}
