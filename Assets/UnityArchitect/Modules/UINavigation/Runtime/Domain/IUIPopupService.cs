using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Presents popups on top of the current screen, stacked or queued.
    /// </summary>
    public interface IUIPopupService
    {
        /// <summary>Gets the route of the popup on top.</summary>
        string CurrentRoute { get; }
        /// <summary>Gets how many popups are shown.</summary>
        int Depth { get; }
        /// <summary>Gets how many popups wait in the queue.</summary>
        int QueuedCount { get; }
        /// <summary>Gets whether a navigation is running.</summary>
        bool IsNavigating { get; }

        /// <summary>Raised after the popup state changes.</summary>
        event Action Changed;

        /// <summary>Shows a popup using the given presentation mode.</summary>
        Task PresentAsync(
            UINavigationRequest request,
            UIPopupPresentationMode mode =
                UIPopupPresentationMode.Enqueue,
            CancellationToken cancellationToken = default);

        /// <summary>Dismisses the top popup; returns false when none is shown.</summary>
        Task<bool> DismissAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Dismisses the popup of <paramref name="route"/> when it is on top. Returns false without closing anything when
        /// another popup, or none, is on top, so a repeated or late request cannot close the wrong popup.
        /// A null or empty <paramref name="route"/> (for example <see cref="CurrentRoute"/> when nothing is shown) matches nothing.
        /// </summary>
        Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default);

        /// <summary>Dismisses every popup, optionally keeping the queue.</summary>
        Task DismissAllAsync(bool clearQueue = true, CancellationToken cancellationToken = default);

        /// <summary>Returns the current popup state.</summary>
        UINavigationSnapshot GetSnapshot();
    }
}
