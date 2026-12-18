using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Loading
{
    /// <summary>Coordinates loading readiness, presentation and owned operations.</summary>
    /// <remarks>
    /// Cancellation requests do not detach admitted work. The application owner must await settlement
    /// before disposing dependent services. Disposal rejects new operations and defers release of
    /// internal synchronization resources until shutdown cancellation and pending operations finish.
    /// </remarks>
    public interface ILoadingFlow
    {
        /// <summary>Waits for a current presentation whose initial progress replay has completed.</summary>
        UniTask WaitUntilReadyAsync(CancellationToken cancellationToken = default);

        /// <summary>Shows the current ready attachment and commits its visibility after successful animation.</summary>
        UniTask ShowAsync(CancellationToken cancellationToken = default);

        /// <summary>Hides a shown presentation; does nothing when it is not shown.</summary>
        UniTask HideAsync(CancellationToken cancellationToken = default);

        void ReportProgress(float progress, string message = null);

        /// <summary>Runs an admitted operation once while the loading presentation is shown.</summary>
        /// <remarks>
        /// Validates and captures minimum display duration before admitting the operation.
        /// Awaits both the operation and minimum display duration to settlement. Cancellation or failure
        /// requests peer cancellation without detaching owned work. Owner cancellation takes precedence,
        /// then substantive operation failure, substantive duration failure, and remaining cancellation.
        /// A successful operation requires the original shown attachment to remain current at settlement.
        /// Operations must not await another operation requiring this loading flow's exclusive gate.
        /// </remarks>
        UniTask RunAsync(Func<CancellationToken, UniTask> operation, CancellationToken cancellationToken = default);
    }
}
