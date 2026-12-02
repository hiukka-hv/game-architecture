using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Navigates between screens with a back stack.
    /// </summary>
    public interface IUIScreenNavigator
    {
        /// <summary>Gets the route of the current screen.</summary>
        string CurrentRoute { get; }
        /// <summary>Gets the number of screens on the stack.</summary>
        int Depth { get; }
        /// <summary>Gets whether a previous screen exists.</summary>
        bool CanGoBack { get; }
        /// <summary>Gets whether a navigation is running.</summary>
        bool IsNavigating { get; }

        /// <summary>Raised after the screen state changes.</summary>
        event Action Changed;

        /// <summary>Shows a screen on top of the current one.</summary>
        Task PushAsync(UINavigationRequest request, CancellationToken cancellationToken = default);

        /// <summary>Replaces the current screen.</summary>
        Task ReplaceAsync(UINavigationRequest request, CancellationToken cancellationToken = default);

        /// <summary>Returns to the previous screen; false when the stack has one screen.</summary>
        Task<bool> PopAsync(CancellationToken cancellationToken = default);

        /// <summary>Goes back one step; false when nothing can be popped.</summary>
        Task<bool> BackAsync(CancellationToken cancellationToken = default);

        /// <summary>Returns the current screen state.</summary>
        UINavigationSnapshot GetSnapshot();
    }
}
