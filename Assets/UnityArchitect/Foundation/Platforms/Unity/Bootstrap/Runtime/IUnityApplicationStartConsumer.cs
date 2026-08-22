using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public interface IUnityApplicationStartConsumer :
        IUnityApplicationConsumer
    {
        UniTask StartApplicationAsync(
            CancellationToken cancellationToken = default);
    }
}
