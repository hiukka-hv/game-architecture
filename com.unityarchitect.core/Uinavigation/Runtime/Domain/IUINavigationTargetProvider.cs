using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Finds or creates the target for a route.
    /// </summary>
    public interface IUINavigationTargetProvider
    {
        /// <summary>Throws when the route is not available for the layer.</summary>
        void Validate(string route, UINavigationLayer layer);

        /// <summary>Gets the target already present at startup.</summary>
        IUINavigationTargetLease AcquireInitial(string route, UINavigationLayer layer);

        /// <summary>Loads or reuses the target for the route.</summary>
        Task<IUINavigationTargetLease> AcquireAsync(
            string route,
            UINavigationLayer layer,
            CancellationToken cancellationToken = default);
    }
}
