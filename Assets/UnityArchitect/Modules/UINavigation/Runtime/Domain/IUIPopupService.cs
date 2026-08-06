using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public interface IUIPopupService
    {
        string CurrentRoute { get; }
        int Depth { get; }
        int QueuedCount { get; }
        bool IsNavigating { get; }

        event Action Changed;

        Task PresentAsync(
            UINavigationRequest request,
            UIPopupPresentationMode mode =
                UIPopupPresentationMode.Enqueue,
            CancellationToken cancellationToken = default);

        Task<bool> DismissAsync(
            CancellationToken cancellationToken = default);

        Task DismissAllAsync(
            bool clearQueue = true,
            CancellationToken cancellationToken = default);

        UINavigationSnapshot GetSnapshot();
    }
}
