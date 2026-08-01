using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Scene
{
    public interface ISceneServiceLifetime
    {
        UniTask InitializeAsync(
            CancellationToken cancellationToken = default);

        UniTask ShutdownAsync(
            CancellationToken cancellationToken = default);
    }
}
