using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Backend adapter that validates and delivers analytics data. The service owns and disposes it.
    /// </summary>
    public interface IAnalyticsProvider : IDisposable
    {
        /// <summary>Throws when the provider cannot accept the event.</summary>
        void ValidateEvent(AnalyticsEvent analyticsEvent);

        /// <summary>Throws when the provider cannot accept the user property.</summary>
        void ValidateUserProperty(AnalyticsUserProperty property);

        /// <summary>Starts the backend with the initial collection state.</summary>
        Task InitializeAsync(bool collectionEnabled, CancellationToken cancellationToken = default);

        /// <summary>Turns backend collection on or off.</summary>
        Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

        /// <summary>Delivers events in order; a failure keeps them queued for the next flush.</summary>
        Task SendBatchAsync(IReadOnlyList<AnalyticsEvent> events, CancellationToken cancellationToken = default);

        /// <summary>Writes or clears user properties in the backend.</summary>
        Task ApplyUserPropertiesAsync(
            IReadOnlyList<AnalyticsUserProperty> properties,
            CancellationToken cancellationToken = default);

        /// <summary>Asks the backend to upload what it has buffered.</summary>
        Task FlushAsync(CancellationToken cancellationToken = default);
    }
}
