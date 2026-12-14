using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Lets the app pause gameplay or audio while a full-screen ad is on screen.
    /// </summary>
    public interface IAdvertisingPresentationGuard
    {
        /// <summary>Acquires a lease before the ad is shown; release it when the ad closes.</summary>
        Task<IAdvertisingPresentationLease> AcquireAsync(
            string placementId,
            AdvertisingBehavior behavior,
            CancellationToken cancellationToken = default);
    }
}
