using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>
    /// Sends analytics to several providers at once, such as Firebase next to an attribution or a realtime backend.
    /// Assign it as the analytics provider; each listed provider keeps its own retry backlog.
    /// </summary>
    [CreateAssetMenu(
        fileName = "CompositeAnalyticsProvider",
        menuName = "Unity Architect/Analytics/Providers/Composite")]
    public sealed class CompositeAnalyticsProviderFactoryAsset : UnityAnalyticsProviderFactoryAsset
    {
        [SerializeField, Tooltip("The providers that receive every event and user property.")]
        private List<UnityAnalyticsProviderFactoryAsset> providers = new List<UnityAnalyticsProviderFactoryAsset>();

        [SerializeField, Min(1), Tooltip("Events kept for one provider that is failing; the oldest are dropped.")]
        private int backlogCapacity = CompositeAnalyticsProvider.DefaultBacklogCapacity;

        public IReadOnlyList<UnityAnalyticsProviderFactoryAsset> Providers => providers;

        public override IAnalyticsProvider CreateProvider(IServiceProvider services)
        {
            ValidateProviders();
            var created = new List<IAnalyticsProvider>(providers.Count);
            try
            {
                foreach (UnityAnalyticsProviderFactoryAsset factory in providers)
                {
                    created.Add(factory.CreateProvider(services) ?? throw new InvalidOperationException(
                        $"{factory.name} created no analytics provider."));
                }

                return new CompositeAnalyticsProvider(created, ReportFailure, backlogCapacity, ReportProgress);
            }
            catch
            {
                foreach (IAnalyticsProvider provider in created)
                {
                    provider.Dispose();
                }

                throw;
            }
        }

        public override ITrackingPermission CreateTrackingPermission()
        {
            foreach (UnityAnalyticsProviderFactoryAsset factory in providers)
            {
                ITrackingPermission permission = factory != null ? factory.CreateTrackingPermission() : null;
                if (permission != null)
                {
                    return permission;
                }
            }

            return null;
        }

        public override void Validate(AnalyticsConfig config)
        {
            ValidateProviders();
            foreach (UnityAnalyticsProviderFactoryAsset factory in providers)
            {
                factory.Validate(config);
            }
        }

        private void ValidateProviders()
        {
            if (providers == null || providers.Count == 0)
            {
                throw new InvalidOperationException($"{name} lists no analytics providers.");
            }

            if (backlogCapacity <= 0)
            {
                throw new InvalidOperationException($"{name} needs a backlog capacity of at least 1.");
            }

            var seen = new HashSet<UnityAnalyticsProviderFactoryAsset>();
            foreach (UnityAnalyticsProviderFactoryAsset factory in providers)
            {
                if (factory == null)
                {
                    throw new InvalidOperationException($"{name} has an empty provider slot.");
                }

                if (factory is CompositeAnalyticsProviderFactoryAsset)
                {
                    throw new InvalidOperationException($"{name} cannot list another composite provider.");
                }

                if (!seen.Add(factory))
                {
                    throw new InvalidOperationException($"{name} lists {factory.name} twice.");
                }
            }
        }

        // Shows on a device which provider is still starting, so a provider that never finishes can be found.
        private static void ReportProgress(string message) => Debug.Log($"[Analytics] {message}");

        private static void ReportFailure(Exception exception)
        {
            Debug.LogWarning($"Analytics provider failure (the other providers continue): {exception.Message}");
        }

#if UNITY_EDITOR
        /// <summary>Creates a composite in tests without an asset file.</summary>
        internal static CompositeAnalyticsProviderFactoryAsset Create(
            IEnumerable<UnityAnalyticsProviderFactoryAsset> providers,
            int backlogCapacity = CompositeAnalyticsProvider.DefaultBacklogCapacity)
        {
            var asset = CreateInstance<CompositeAnalyticsProviderFactoryAsset>();
            asset.providers = new List<UnityAnalyticsProviderFactoryAsset>(providers);
            asset.backlogCapacity = backlogCapacity;
            return asset;
        }
#endif
    }
}
