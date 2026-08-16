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
        event Action<AdvertisingClick> ClickRecorded;
        event Action<AdvertisingRevenue> RevenuePaid;
        event Action<AdvertisingFailure> FailureReported;

        Task InitializeAsync(
            CancellationToken cancellationToken = default);

        AdvertisingAccessDecision CanShow(string placementId);

        bool IsRemoved(string placementId);

        void SetRemoved(string placementId, bool removed);

        Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingShowResult> ShowAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> ShowDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default);

        Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default);
    }
}
