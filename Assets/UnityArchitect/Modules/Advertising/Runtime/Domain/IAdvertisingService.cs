using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    public interface IAdvertisingService
    {
        AdvertisingServiceSnapshot Current { get; }

        event Action<AdvertisingServiceSnapshot> Changed;
        event Action<AdvertisingShowResult> ShowCompleted;
        event Action<AdvertisingImpression> ImpressionRecorded;
        event Action<AdvertisingRevenue> RevenuePaid;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        AdvertisingAccessDecision CanShow(string placementId);

        Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingShowResult> ShowAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> ShowBannerAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> SetBannerVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default);
    }
}
