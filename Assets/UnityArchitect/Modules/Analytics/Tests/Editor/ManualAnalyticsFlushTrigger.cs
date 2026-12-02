using System;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    internal sealed class ManualAnalyticsFlushTrigger :
        IAnalyticsFlushTrigger
    {
        public event Action FlushRequested;

        public void Raise()
        {
            FlushRequested?.Invoke();
        }
    }
}
