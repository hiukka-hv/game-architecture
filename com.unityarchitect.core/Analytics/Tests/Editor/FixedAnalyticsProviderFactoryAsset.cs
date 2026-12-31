using System;
using UnityArchitect.Platforms.Unity.Analytics;

namespace UnityArchitect.Systems.Analytics.Tests
{
    /// <summary>A provider factory for tests that hands out a recording provider.</summary>
    internal sealed class FixedAnalyticsProviderFactoryAsset : UnityAnalyticsProviderFactoryAsset
    {
        public override IAnalyticsProvider CreateProvider(IServiceProvider services) =>
            new RecordingAnalyticsProvider();

        public ITrackingPermission TrackingPermission { get; set; }

        public override ITrackingPermission CreateTrackingPermission() => TrackingPermission;
    }
}
