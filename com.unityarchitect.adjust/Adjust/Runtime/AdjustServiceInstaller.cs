using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Platforms.Unity.IAP;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Adds Adjust to the app: the <see cref="AdjustRuntime"/>, ad revenue from the advertising service, the
    /// attribution user properties and the Adjust and advertising ids for purchase reports. Put it in the scene
    /// that installs analytics (the Persistent scene) and list the
    /// Adjust analytics provider in the composite analytics provider, which starts Adjust once consent allows.
    /// </summary>
    [AddComponentMenu("Unity Architect/Adjust Services")]
    [DisallowMultipleComponent]
    public sealed class AdjustServiceInstaller : UnitySceneServiceInstaller
    {
        [SerializeField] private AdjustConfig settings;

        protected override void ValidateConfiguration()
        {
            Require(settings, nameof(settings)).Validate();
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            AdjustConfig configured = settings;
            services.AddSingleton(provider =>
                AdjustRuntimes.Resolve(null, configured, nameof(AdjustServiceInstaller), out bool _));
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
            {
                IAdvertisingService advertising = provider.GetService<IAdvertisingService>();
                return advertising == null
                    ? NoLifetime.Instance
                    : new AdjustAdRevenueTracker(advertising, provider.GetRequiredService<AdjustRuntime>(), Warn);
            });

            services.AddSingleton<IIAPDeviceIdSource>(provider => new AdjustIAPDeviceIdSource(
                provider.GetRequiredService<AdjustRuntime>(), UnityIAPDeviceIdSource.Instance,
                AdjustIAPDeviceIdSource.Timeout));

            if (!configured.AttributionUserProperties)
            {
                return;
            }

            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
            {
                IAnalyticsService analytics = provider.GetService<IAnalyticsService>();
                return analytics == null
                    ? NoLifetime.Instance
                    : new AdjustAttributionTracker(provider.GetRequiredService<AdjustRuntime>(), analytics, Warn);
            });
        }

        private static void Warn(string message) => Debug.LogWarning(message);

        private sealed class NoLifetime : ISceneServiceLifetime
        {
            public static readonly NoLifetime Instance = new NoLifetime();

            public UniTask InitializeAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;

            public UniTask ShutdownAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;
        }
    }
}
