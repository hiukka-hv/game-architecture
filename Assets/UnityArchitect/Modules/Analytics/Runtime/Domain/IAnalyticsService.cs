using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Queues analytics events and user properties and delivers them to a provider in batches.
    /// Tracking never blocks: events are validated, queued and sent in the background.
    /// </summary>
    public interface IAnalyticsService
    {
        /// <summary>Gets the latest service snapshot.</summary>
        AnalyticsServiceSnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<AnalyticsServiceSnapshot> Changed;

        /// <summary>Initializes the provider and applies pending collection and user property state.</summary>
        Task InitializeAsync(CancellationToken cancellationToken = default);

        /// <summary>Queues a named event; invalid input throws, and a disposed service drops the event instead.</summary>
        AnalyticsTrackResult Track(string eventName, IReadOnlyDictionary<string, AnalyticsValue> properties = null);

        /// <summary>Queues a typed event request; a disposed service drops it instead of throwing.</summary>
        AnalyticsTrackResult Track(AnalyticsEventRequest request);

        /// <summary>Replaces the properties merged into every later event.</summary>
        void SetDefaultProperties(IReadOnlyDictionary<string, AnalyticsValue> properties);

        /// <summary>Sets a user property; the latest value wins until the provider is ready.</summary>
        void SetUserProperty(string name, AnalyticsValue value);

        /// <summary>Clears a user property.</summary>
        void ClearUserProperty(string name);

        /// <summary>Applies several user property changes at once.</summary>
        void SetUserProperties(IReadOnlyList<AnalyticsUserProperty> properties);

        /// <summary>Turns collection on or off; disabling drops queued events.</summary>
        Task SetCollectionEnabledAsync(bool enabled, CancellationToken cancellationToken = default);

        /// <summary>Sends every queued event and asks the provider to flush.</summary>
        Task FlushAsync(CancellationToken cancellationToken = default);
    }
}
