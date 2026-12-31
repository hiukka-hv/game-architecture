using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Creates the Adjust analytics provider. List it in a composite provider next to Firebase. With the Adjust
    /// Services installer it uses that installer's runtime; without it, assign <c>Settings</c> and the provider also
    /// reports ad revenue and attribution itself, so a game adds Adjust through its configs only.
    /// </summary>
    [CreateAssetMenu(fileName = "AdjustAnalyticsProvider", menuName = "Unity Architect/Analytics/Providers/Adjust")]
    public sealed class AdjustAnalyticsProviderFactoryAsset : UnityAnalyticsProviderFactoryAsset
    {
        [SerializeField, Tooltip("Used when no Adjust Services installer is in the scene.")]
        private AdjustConfig settings;

        public override IAnalyticsProvider CreateProvider(IServiceProvider services)
        {
            AdjustRuntime runtime =
                AdjustRuntimes.Resolve(services, settings, "The Adjust analytics provider", out bool standalone);
            if (!standalone)
            {
                return new AdjustAnalyticsProvider(runtime);
            }

            return new AdjustAnalyticsProvider(runtime, () => CreateCompanions(services, runtime));
        }

        public override ITrackingPermission CreateTrackingPermission()
        {
            bool asks = settings != null && settings.RequestTrackingPermission &&
                Application.platform == RuntimePlatform.IPhonePlayer;
            return asks
                ? new AdjustTrackingPermission(UnityAdjustSdk.RequestTrackingPermission,
                    TimeSpan.FromSeconds(settings.TrackingPermissionTimeoutSeconds))
                : null;
        }

        // Without the installer, the provider runs what the installer would: ad revenue and attribution tracking.
        private static IEnumerable<ISceneServiceLifetime> CreateCompanions(IServiceProvider services,
            AdjustRuntime runtime)
        {
            IAdvertisingService advertising = services?.GetService<IAdvertisingService>();
            if (advertising != null)
            {
                yield return new AdjustAdRevenueTracker(advertising, runtime, Debug.LogWarning);
            }

            IAnalyticsService analytics = services?.GetService<IAnalyticsService>();
            if (analytics != null && runtime.Settings.AttributionUserProperties)
            {
                yield return new AdjustAttributionTracker(runtime, analytics, Debug.LogWarning);
            }
        }
    }
}
