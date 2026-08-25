using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    public interface IApplicationRouteContributor
    {
        int Order { get; }

        bool AppliesTo(ApplicationRoute route);

        UniTask<IApplicationRouteLease> PrepareAsync(
            ApplicationRoute route,
            CancellationToken cancellationToken = default);
    }
}
