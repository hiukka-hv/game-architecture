using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    internal sealed class ManualAnalyticsUserPropertySource :
        IAnalyticsUserPropertySource
    {
        public IReadOnlyList<AnalyticsUserProperty> Current { get; }

        public event Action<AnalyticsUserProperty> Changed;
        public event Action<Exception> Failed;

        public ManualAnalyticsUserPropertySource(params AnalyticsUserProperty[] current)
        {
            Current = current;
        }

        public void Raise(AnalyticsUserProperty property)
        {
            Changed?.Invoke(property);
        }

        public void RaiseFailure(Exception exception)
        {
            Failed?.Invoke(exception);
        }
    }
}
