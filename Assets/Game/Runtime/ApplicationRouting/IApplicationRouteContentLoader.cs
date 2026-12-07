using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    /// <summary>
    /// Loads the data a route's scene reads while it initializes, such as configs and catalogs that only that route
    /// uses. The navigator calls it before the route scene loads and releases its lease after the scene unloads, so
    /// the data lives exactly as long as the route. Work on the scene itself belongs to
    /// <see cref="IApplicationRouteContributor"/>.
    /// </summary>
    public interface IApplicationRouteContentLoader
    {
        int Order { get; }

        bool AppliesTo(ApplicationRoute route);

        /// <summary>Loads the route content and transfers its ownership to the navigator through a non-null lease.</summary>
        /// <remarks>On failure, the loader settles its own untransferred resources. A returned lease transfers
        /// ownership even if cancellation has been requested.</remarks>
        UniTask<IApplicationRouteLease> LoadContentAsync(
            ApplicationRoute route, CancellationToken cancellationToken = default);
    }
}
