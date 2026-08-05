using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public interface IUIScreenNavigator
    {
        string CurrentRoute { get; }
        int Depth { get; }
        bool CanGoBack { get; }
        bool IsNavigating { get; }

        event Action Changed;

        Task PushAsync(
            UINavigationRequest request,
            CancellationToken cancellationToken = default);

        Task ReplaceAsync(
            UINavigationRequest request,
            CancellationToken cancellationToken = default);

        Task<bool> PopAsync(
            CancellationToken cancellationToken = default);

        Task<bool> BackAsync(
            CancellationToken cancellationToken = default);

        UINavigationSnapshot GetSnapshot();
    }
}
