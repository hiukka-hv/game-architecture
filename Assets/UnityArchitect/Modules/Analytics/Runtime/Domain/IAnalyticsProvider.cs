using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    public interface IAnalyticsProvider : IDisposable
    {
        void ValidateEvent(AnalyticsEvent analyticsEvent);

        Task InitializeAsync(
            bool collectionEnabled,
            CancellationToken cancellationToken = default);

        Task SetCollectionEnabledAsync(
            bool enabled,
            CancellationToken cancellationToken = default);

        Task SendBatchAsync(
            IReadOnlyList<AnalyticsEvent> events,
            CancellationToken cancellationToken = default);

        Task FlushAsync(
            CancellationToken cancellationToken = default);
    }
}
