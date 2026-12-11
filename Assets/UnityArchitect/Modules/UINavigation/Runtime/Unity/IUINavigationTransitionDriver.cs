using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.UINavigation
{
    /// <summary>
    /// Moves a navigation transition by hand, for example a finger dragging a sheet. A transition that supports it
    /// finds the driver among the parents of its target and follows <see cref="Progress"/> while
    /// <see cref="IsDriving"/>; when the finger lifts it finishes on its own toward the released state.
    /// </summary>
    public interface IUINavigationTransitionDriver
    {
        /// <summary>True while the finger holds the target.</summary>
        bool IsDriving { get; }

        /// <summary>True after a release that dismisses the target, until it is gone: the panel stays where it is.</summary>
        bool IsClosing { get; }

        /// <summary>How far the target is shown: 0 hidden, 1 fully shown.</summary>
        float Progress { get; }

        /// <summary>
        /// Completes when the finger lifts. True means the release keeps the target shown; false means it is about to
        /// be dismissed, so an entering transition stops where it is.
        /// </summary>
        UniTask<bool> WaitForReleaseAsync(CancellationToken cancellationToken = default);
    }
}
