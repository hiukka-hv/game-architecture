using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.UINavigation
{
    public interface IUINavigationPreloader
    {
        Task PreloadAsync(
            CancellationToken cancellationToken = default);
    }
}
