using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    internal sealed class RecordingAnalyticsEventObserver :
        IAnalyticsEventObserver
    {
        public AnalyticsEvent Event { get; private set; }
        public AnalyticsTrackResult Result { get; private set; }

        public void Observe(AnalyticsEvent analyticsEvent, AnalyticsTrackResult result)
        {
            Event = analyticsEvent;
            Result = result;
        }
    }
}
