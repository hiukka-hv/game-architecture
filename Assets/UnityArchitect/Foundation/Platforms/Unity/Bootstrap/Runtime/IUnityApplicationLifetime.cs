using System.Threading;
using Cysharp.Threading.Tasks;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    /// <summary>Observes startup and requests shutdown of the application owned by the bootstrap.</summary>
    public interface IUnityApplicationLifetime
    {
        /// <summary>Observes startup from composition through execution and retained cleanup; cancellation affects only the wait.</summary>
        UniTask WaitForStartupAsync(CancellationToken cancellationToken = default);

        /// <summary>Requests startup cancellation, awaits its completion, then shuts down owned services.</summary>
        /// <remarks>
        /// Cancellation affects only the caller's wait. Before startup this is a no-op.
        /// Owned startup must settle before scene or service shutdown, including retained cleanup.
        /// Startup callbacks may request shutdown but must return before awaiting its completion.
        /// </remarks>
        UniTask ShutdownAsync(CancellationToken cancellationToken = default);
    }
}
