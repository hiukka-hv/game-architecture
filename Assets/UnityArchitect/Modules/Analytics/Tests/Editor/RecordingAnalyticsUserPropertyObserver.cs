using System.Collections.Generic;

namespace UnityArchitect.Systems.Analytics.Tests
{
    internal sealed class RecordingAnalyticsUserPropertyObserver :
        IAnalyticsUserPropertyObserver
    {
        public List<AnalyticsUserProperty> Properties { get; } = new List<AnalyticsUserProperty>();

        public void Observe(AnalyticsUserProperty property)
        {
            Properties.Add(property);
        }
    }
}
