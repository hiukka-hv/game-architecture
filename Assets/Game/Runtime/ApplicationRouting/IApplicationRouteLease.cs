using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.ApplicationRouting
{
    public interface IApplicationRouteLease
    {
        /// <summary>Releases route-owned content in reverse contributor order.</summary>
        /// <remarks>
        /// A lease that retains retry-safe cleanup after an attempt must implement
        /// UnityArchitect.Core.Application.IShutdownCleanupState. While it reports
        /// pending cleanup, the navigator retains this lease, earlier leases and
        /// the containing scene. Shutdown can retry only that retained work.
        /// Without pending cleanup, a failed release is terminal: it is reported
        /// but not repeated. A legacy lease without that interface must finish
        /// ownership in its single release attempt, including failure paths.
        /// Caller cancellation must not abandon resources already owned.
        /// </remarks>
        UniTask ReleaseAsync(
            CancellationToken cancellationToken = default);
    }
}
