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

        UniTask WaitForMinimumDisplayDurationAsync(
            CancellationToken cancellationToken = default);

        UniTask RunAsync(
            Func<CancellationToken, UniTask> operation,
            CancellationToken cancellationToken = default);
    }
}
