using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Public entry point for ads: shows, preloads and manages placements declared in the catalog.
    /// Expected failures are reported as results instead of thrown.
    /// </summary>
    public interface IAdvertisingService
    {
        /// <summary>Gets the latest service snapshot.</summary>
        AdvertisingServiceSnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<AdvertisingServiceSnapshot> Changed;
        /// <summary>Raised when a full-screen show finishes, whatever its outcome.</summary>
        event Action<AdvertisingShowResult> ShowCompleted;
        /// <summary>Raised when the provider records an impression.</summary>
        event Action<AdvertisingImpression> ImpressionRecorded;
        /// <summary>Raised when the user clicks an ad.</summary>
        event Action<AdvertisingClick> ClickRecorded;
        /// <summary>Raised when the provider reports ad revenue.</summary>
        event Action<AdvertisingRevenue> RevenuePaid;
        /// <summary>Raised when the provider or service reports a failure.</summary>
        event Action<AdvertisingFailure> FailureReported;

        /// <summary>Initializes consent and the provider; repeated calls share one initialization.</summary>
        Task InitializeAsync(CancellationToken cancellationToken = default);

        /// <summary>Evaluates access policies for the placement without showing anything.</summary>
        AdvertisingAccessDecision CanShow(string placementId);

        /// <summary>Returns whether ads were removed (for example by purchase) for the placement.</summary>
        bool IsRemoved(string placementId);

        /// <summary>Marks the placement as removed or restores it.</summary>
        void SetRemoved(string placementId, bool removed);

        /// <summary>Loads an ad for the placement ahead of showing it.</summary>
        Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        /// <summary>Shows a full-screen ad when access policies allow it.</summary>
        Task<AdvertisingShowResult> ShowAsync(string placementId, CancellationToken cancellationToken = default);

        /// <summary>Shows a banner or native display ad.</summary>
        Task<AdvertisingOperationResult> ShowDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        /// <summary>Hides or reveals a loaded display ad without destroying it.</summary>
        Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default);

        /// <summary>Moves or resizes a native overlay ad.</summary>
        Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>Destroys the display ad and releases its resources.</summary>
        Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default);
    }
}
