using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Defines initialization and shutdown for a service owned by one scene
    /// service scope. Shutdown must be safe before, during, and after
    /// initialization, including after initialization throws or is cancelled.
    /// </summary>
    public interface ISceneServiceLifetime
    {
        /// <summary>
        /// Acquires the resources owned by this scene service lifetime.
        /// </summary>
        UniTask InitializeAsync(
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Releases any ownership acquired by initialization. The containing
        /// scope calls this method when initialization fails or is cancelled.
        /// </summary>
        UniTask ShutdownAsync(
            CancellationToken cancellationToken = default);
    }
}
