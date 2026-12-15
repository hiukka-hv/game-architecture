using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Analytics provider for Adjust. It starts Adjust with the service's collection state and sends the events
    /// listed in <see cref="AdjustSettings"/> as Adjust events; other events and user properties stay out of Adjust.
    /// Use it next to the main analytics provider in a composite.
    /// </summary>
    internal sealed class AdjustAnalyticsProvider : IAnalyticsProvider
    {
        private readonly AdjustRuntime _runtime;

        public AdjustAnalyticsProvider(AdjustRuntime runtime)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
        }

        public void ValidateUserProperty(AnalyticsUserProperty property)
        {
        }

        public Task InitializeAsync(bool collectionEnabled, CancellationToken cancellationToken = default)
        {
            return SetCollectionEnabledAsync(collectionEnabled, cancellationToken);
        }

        public Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _runtime.SetCollectionEnabled(enabled);
            return Task.CompletedTask;
        }

        public Task SendBatchAsync(IReadOnlyList<AnalyticsEvent> events, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (AnalyticsEvent analyticsEvent in events)
            {
                _runtime.TrackMappedEvent(analyticsEvent.Name);
            }

            return Task.CompletedTask;
        }

        public Task ApplyUserPropertiesAsync(
            IReadOnlyList<AnalyticsUserProperty> properties,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }

        public Task FlushAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Dispose()
        {
        }
    }
}
