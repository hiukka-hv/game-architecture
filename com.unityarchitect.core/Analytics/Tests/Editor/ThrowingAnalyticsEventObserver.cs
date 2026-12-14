using System;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    internal sealed class ThrowingAnalyticsEventObserver :
        IAnalyticsEventObserver
    {
        public void Observe(AnalyticsEvent analyticsEvent, AnalyticsTrackResult result)
        {
            throw new InvalidOperationException("Observer failed.");
        }
    }
}
