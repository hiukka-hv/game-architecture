using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Provider-facing adapter that talks to one ad SDK. The service owns the gateway and disposes it.
    /// </summary>
    public interface IAdvertisingGateway : IDisposable
    {
        /// <summary>Gets the latest gateway snapshot.</summary>
        AdvertisingGatewaySnapshot Current { get; }

        /// <summary>Raised after <see cref="Current"/> changes.</summary>
        event Action<AdvertisingGatewaySnapshot> Changed;
        /// <summary>Raised when the SDK records an impression.</summary>
        event Action<AdvertisingImpression> ImpressionRecorded;
        /// <summary>Raised when the user clicks an ad.</summary>
        event Action<AdvertisingClick> ClickRecorded;
        /// <summary>Raised when the SDK reports revenue.</summary>
        event Action<AdvertisingRevenue> RevenuePaid;
        /// <summary>Raised when the SDK reports a failure.</summary>
        event Action<AdvertisingFailure> FailureReported;

        /// <summary>Starts the SDK and registers the placements.</summary>
        Task InitializeAsync(
            IReadOnlyList<AdvertisingPlacementDefinition> placements,
            CancellationToken cancellationToken = default);

        /// <summary>Loads an ad for the placement.</summary>
        Task<AdvertisingOperationResult> PreloadAsync(
            string placementId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Shows a full-screen ad and completes when it closes. When no ad is ready it returns
        /// <c>NotReady</c> without waiting for a load (it may start one); callers use
        /// <see cref="PreloadAsync"/> and observe readiness first.
        /// </summary>
        Task<AdvertisingShowResult> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>Hides or reveals a display ad.</summary>
        Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
            string placementId,
            bool visible,
            CancellationToken cancellationToken = default);

        /// <summary>Destroys a display ad.</summary>
        Task<AdvertisingOperationResult> DestroyDisplayAsync(
            string placementId,
            CancellationToken cancellationToken = default);
    }
}
