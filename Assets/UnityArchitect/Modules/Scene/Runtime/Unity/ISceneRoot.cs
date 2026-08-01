using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Scene
{
    public interface ISceneRoot
    {
        bool IsInitialized { get; }

        bool IsEntered { get; }

        UniTask InitializeAsync(
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken = default);

        UniTask EnterAsync(
            CancellationToken cancellationToken = default);

        UniTask ExitAsync(
            CancellationToken cancellationToken = default);

        UniTask ShutdownAsync(
            CancellationToken cancellationToken = default);
    }
}
