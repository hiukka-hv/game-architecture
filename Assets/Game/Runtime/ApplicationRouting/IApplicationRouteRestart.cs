using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    /// <summary>Rebuilds route-owned consumers without restarting application or SDK services.</summary>
    public interface IApplicationRouteRestart
    {
        bool IsRestartPending { get; }

        // Preparation may fail without releasing the old routes. Replacement runs only after their release.
        // After release starts, caller cancellation cannot abandon the handoff; application shutdown can.
        UniTask RestartAsync(
            Func<CancellationToken, UniTask> prepare,
            Func<CancellationToken, UniTask> replaceSession,
            CancellationToken cancellationToken = default);

        UniTask RetryRestartAsync(CancellationToken cancellationToken = default);
    }
}
