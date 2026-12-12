using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    public interface IApplicationRouteContributor
    {
        int Order { get; }

        bool AppliesTo(ApplicationRoute route);

        /// <summary>Prepares route content and transfers its ownership to the navigator through a non-null lease.</summary>
        /// <remarks>On failure, the contributor settles its own untransferred resources. A returned lease transfers
        /// ownership even if cancellation has been requested; the navigator owns its subsequent rollback.</remarks>
        UniTask<IApplicationRouteLease> PrepareAsync(ApplicationRoute route, CancellationToken cancellationToken = default);
    }
}
