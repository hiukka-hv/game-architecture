using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    /// <summary>
    /// Visual layer of the simulation gateway that stands in for real ads in the editor.
    /// </summary>
    public interface IAdvertisingSimulationPresentation : IDisposable
    {
        /// <summary>Raised with the placement id when the simulated ad is clicked.</summary>
        event Action<string> Clicked;

        /// <summary>Prepares the presentation for the placements.</summary>
        void Initialize(IReadOnlyList<AdvertisingPlacementDefinition> placements);

        /// <summary>Hides or reveals a simulated display ad.</summary>
        Task SetDisplayVisibleAsync(string placementId, bool visible, CancellationToken cancellationToken = default);

        /// <summary>Moves or resizes the simulated native overlay.</summary>
        Task UpdateNativeOverlayAsync(
            AdvertisingNativeOverlayRequest request,
            CancellationToken cancellationToken = default);

        /// <summary>Removes the simulated display ad.</summary>
        Task DestroyDisplayAsync(string placementId, CancellationToken cancellationToken = default);

        /// <summary>Shows a simulated full-screen ad and completes with the user outcome.</summary>
        Task<AdvertisingSimulationShowOutcome> ShowAsync(
            AdvertisingShowRequest request,
            CancellationToken cancellationToken = default);
    }
}
