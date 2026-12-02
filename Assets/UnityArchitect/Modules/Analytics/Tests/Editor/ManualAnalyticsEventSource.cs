using System;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    internal sealed class ManualAnalyticsEventSource : IAnalyticsEventSource
    {
        public event Action<AnalyticsEventRequest> Requested;

        public void Raise(AnalyticsEventRequest request)
        {
            Requested?.Invoke(request);
        }
    }
}
