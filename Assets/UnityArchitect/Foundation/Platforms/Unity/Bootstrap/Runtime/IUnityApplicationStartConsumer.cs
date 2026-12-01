using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    public interface IUnityApplicationStartConsumer : IUnityApplicationConsumer
    {
        /// <summary>
        /// Runs startup and completes only after execution and cooperative cancellation cleanup settle.
        /// </summary>
        /// <remarks>Do not await the application's own startup or shutdown from this operation.</remarks>
        UniTask StartApplicationAsync(CancellationToken cancellationToken = default);
    }
}
