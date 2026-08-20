using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    public interface IAnalyticsService
    {
        AnalyticsServiceSnapshot Current { get; }

        event Action<AnalyticsServiceSnapshot> Changed;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        AnalyticsTrackResult Track(
            string eventName,
            IReadOnlyDictionary<string, AnalyticsValue> properties = null);

        AnalyticsTrackResult Track(AnalyticsEventRequest request);

        void SetDefaultProperties(
            IReadOnlyDictionary<string, AnalyticsValue> properties);

        void SetUserProperty(string name, AnalyticsValue value);

        void ClearUserProperty(string name);

        void SetUserProperties(
            IReadOnlyList<AnalyticsUserProperty> properties);

        Task SetCollectionEnabledAsync(
            bool enabled,
            CancellationToken cancellationToken = default);

        Task FlushAsync(
            CancellationToken cancellationToken = default);
    }
}
