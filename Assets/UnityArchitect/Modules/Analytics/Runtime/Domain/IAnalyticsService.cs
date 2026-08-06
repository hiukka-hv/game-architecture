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

        Task FlushAsync(
            CancellationToken cancellationToken = default);
    }
}
