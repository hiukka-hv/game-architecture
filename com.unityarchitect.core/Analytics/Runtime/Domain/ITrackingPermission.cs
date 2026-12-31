using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Asks the player for the platform's permission to track, such as App Tracking Transparency on iOS. The app asks
    /// once per start, on the main thread, before analytics and ads start; the platform remembers the answer.
    /// </summary>
    public interface ITrackingPermission
    {
        /// <summary>
        /// Completes when the player has answered, whatever the answer, or when the implementation stops waiting.
        /// Throws only when <paramref name="cancellationToken"/> is cancelled or the request itself fails.
        /// </summary>
        Task RequestAsync(CancellationToken cancellationToken = default);
    }
}
