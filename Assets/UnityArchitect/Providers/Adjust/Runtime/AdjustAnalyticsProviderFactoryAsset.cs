using System;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Creates the Adjust analytics provider. List it in a composite provider next to Firebase; it needs the Adjust
    /// Services installer in the same scene as the analytics installer.
    /// </summary>
    [CreateAssetMenu(fileName = "AdjustAnalyticsProvider", menuName = "Unity Architect/Analytics/Providers/Adjust")]
    public sealed class AdjustAnalyticsProviderFactoryAsset : UnityAnalyticsProviderFactoryAsset
    {
        public override IAnalyticsProvider CreateProvider(IServiceProvider services)
        {
            AdjustRuntime runtime = services?.GetService<AdjustRuntime>() ?? throw new InvalidOperationException(
                "The Adjust analytics provider needs the Adjust Services installer in the Persistent scene.");
            return new AdjustAnalyticsProvider(runtime);
        }
    }
}
