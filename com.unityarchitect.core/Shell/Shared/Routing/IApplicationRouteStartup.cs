using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    /// <summary>Owns initial route loading, preparation and the committed startup handoff.</summary>
    /// <remarks>Activation commits CurrentRoute before loading cleanup. Committed handoff failures remain observable
    /// and do not trigger a second activation. Cancellation cannot detach admitted scene operations or lease cleanup.
    /// Shutdown closes admission and awaits all admitted operations before route ownership is released.</remarks>
    internal interface IApplicationRouteStartup
    {
        ApplicationRoute InitialRoute { get; }

        UniTask LoadInitialRouteAsync(IProgress<float> progress, CancellationToken cancellationToken = default);
        UniTask PrepareInitialRouteAsync(CancellationToken cancellationToken = default);
        UniTask EnterInitialRouteAsync(CancellationToken cancellationToken = default);
    }
}
