using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Warms up navigation targets before they are needed.
    /// </summary>
    public interface IUINavigationPreloader
    {
        /// <summary>Preloads the targets configured for preloading.</summary>
        Task PreloadAsync(CancellationToken cancellationToken = default);
    }
}
