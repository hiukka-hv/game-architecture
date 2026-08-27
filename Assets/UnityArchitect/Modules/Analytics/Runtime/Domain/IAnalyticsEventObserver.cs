namespace UnityArchitect.Systems.Analytics
{
    public interface IAnalyticsEventObserver
    {
        void Observe(
            AnalyticsEvent analyticsEvent,
            AnalyticsTrackResult result);
    }
}
