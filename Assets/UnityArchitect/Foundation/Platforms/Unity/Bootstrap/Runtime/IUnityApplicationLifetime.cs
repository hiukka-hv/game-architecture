using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public interface IUnityApplicationLifetime
    {
        UniTask WaitForStartupAsync(
            CancellationToken cancellationToken = default);

        UniTask ShutdownAsync(
            CancellationToken cancellationToken = default);
    }
}
