using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    /// <summary>Rebuilds route-owned consumers without restarting application or SDK services.</summary>
    /// <remarks>Preparation may fail without releasing old routes. After release starts, caller cancellation
    /// cannot detach the handoff. Shutdown closes admission and awaits settlement before releasing dependencies.</remarks>
    public interface IApplicationRouteRestart
    {
        bool IsRestartPending { get; }

        UniTask RestartAsync(Func<CancellationToken, UniTask> prepare, Func<CancellationToken, UniTask> replaceSession,
            CancellationToken cancellationToken = default);

        UniTask RetryRestartAsync(CancellationToken cancellationToken = default);
    }
}
