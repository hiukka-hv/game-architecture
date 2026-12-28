using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Analytics provider for Adjust. It starts Adjust with the service's collection state and sends the events
    /// listed in <see cref="AdjustConfig"/> as Adjust events; other events and user properties stay out of Adjust.
    /// Use it next to the main analytics provider in a composite. Without the Adjust Services installer it also runs
    /// the ad revenue and attribution trackers from initialization until disposal.
    /// </summary>
    internal sealed class AdjustAnalyticsProvider : IAnalyticsProvider
    {
        private readonly AdjustRuntime _runtime;
        private readonly Func<IEnumerable<ISceneServiceLifetime>> _createCompanions;
        private List<ISceneServiceLifetime> _companions;

        /// <param name="createCompanions">Trackers the provider runs when no installer does; null for none.</param>
        public AdjustAnalyticsProvider(AdjustRuntime runtime,
            Func<IEnumerable<ISceneServiceLifetime>> createCompanions = null)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _createCompanions = createCompanions;
        }

        public void ValidateEvent(AnalyticsEvent analyticsEvent)
        {
        }

        public void ValidateUserProperty(AnalyticsUserProperty property)
        {
        }

        public async Task InitializeAsync(bool collectionEnabled, CancellationToken cancellationToken = default)
        {
            await UniTask.SwitchToMainThread(cancellationToken);
            await SetCollectionEnabledAsync(collectionEnabled, cancellationToken);
            if (_companions != null || _createCompanions == null)
            {
                return;
            }

            _companions = new List<ISceneServiceLifetime>(_createCompanions());
            foreach (ISceneServiceLifetime companion in _companions)
            {
                await companion.InitializeAsync(cancellationToken);
            }
        }

        public async Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await UniTask.SwitchToMainThread(cancellationToken);
            _runtime.SetCollectionEnabled(enabled);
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
            if (_companions == null)
            {
                return;
            }

            foreach (ISceneServiceLifetime companion in _companions)
            {
                companion.ShutdownAsync().Forget();
            }

            _companions = null;
        }
    }
}
