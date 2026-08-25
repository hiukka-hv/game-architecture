using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    internal interface IApplicationRouteStartup
    {
        ApplicationRoute InitialRoute { get; }

        UniTask LoadInitialRouteAsync(
            IProgress<float> progress,
            CancellationToken cancellationToken = default);

        UniTask PrepareInitialRouteAsync(
            CancellationToken cancellationToken = default);

        UniTask EnterInitialRouteAsync(
            CancellationToken cancellationToken = default);
    }
}
