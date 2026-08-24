using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Loading
{
    public interface ILoadingFlow
    {
        UniTask WaitUntilReadyAsync(
            CancellationToken cancellationToken = default);

        UniTask ShowAsync(
            CancellationToken cancellationToken = default);

        void ReportProgress(
            float progress,
            string message = null);

        UniTask RunAsync(
            Func<CancellationToken, UniTask> operation,
            CancellationToken cancellationToken = default);
    }
}
