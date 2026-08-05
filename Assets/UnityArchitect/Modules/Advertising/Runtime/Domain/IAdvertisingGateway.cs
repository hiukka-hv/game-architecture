using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    public interface IAdvertisingGateway : IDisposable
    {
        AdvertisingGatewaySnapshot Current { get; }

        event Action<AdvertisingGatewaySnapshot> Changed;
        event Action<AdvertisingImpression> ImpressionRecorded;
        event Action<AdvertisingRevenue> RevenuePaid;

        Task InitializeAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingShowResult> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> SetBannerVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default);
    }
}
