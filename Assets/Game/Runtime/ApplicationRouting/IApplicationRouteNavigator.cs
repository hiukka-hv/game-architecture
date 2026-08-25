using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    public interface IApplicationRouteNavigator
    {
        ApplicationRoute CurrentRoute { get; }

        bool IsNavigating { get; }

        UniTask NavigateAsync(
            ApplicationRoute targetRoute,
            CancellationToken cancellationToken = default);
    }
}
