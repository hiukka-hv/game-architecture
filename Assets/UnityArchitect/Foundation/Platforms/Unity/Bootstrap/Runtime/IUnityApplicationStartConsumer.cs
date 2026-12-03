using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    /// <summary>The single consumer that runs application startup; the initial composition must contain exactly one.</summary>
    public interface IUnityApplicationStartConsumer : IUnityApplicationConsumer
    {
        /// <summary>
        /// Runs startup and completes only after owned execution and retained cancellation cleanup settle.
        /// </summary>
        /// <remarks>
        /// Do not detach owned work or await the application's own startup or shutdown from this
        /// operation or its callbacks. Retained cleanup may have no finite completion bound.
        /// </remarks>
        UniTask StartApplicationAsync(CancellationToken cancellationToken = default);
    }
}
