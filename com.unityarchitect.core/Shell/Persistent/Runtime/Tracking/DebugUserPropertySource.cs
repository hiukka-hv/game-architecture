using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;

namespace Game.Tracking
{
    /// <summary>Marks sandbox builds with the <c>debug</c> user property so their data can be filtered out.</summary>
    internal sealed class DebugUserPropertySource : ITrackingUserPropertySource
    {
        public const string PropertyName = "debug";

        private readonly bool _isDebug;

        public DebugUserPropertySource(bool isDebug)
        {
            _isDebug = isDebug;
        }

        public void Collect(IDictionary<string, AnalyticsValue> properties) =>
            properties[PropertyName] = AnalyticsValue.FromBoolean(_isDebug);
    }
}
