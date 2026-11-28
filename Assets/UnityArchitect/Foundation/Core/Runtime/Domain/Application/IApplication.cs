using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Application
{
    /// <summary>
    /// A built application: its root service provider plus ordered, retry-safe shutdown.
    /// </summary>
    /// <remarks>
    /// Call <see cref="ShutdownAsync"/> before <see cref="IDisposable.Dispose"/> once the
    /// application has started. Dispose is rejected while shutdown runs or cleanup is pending,
    /// and Dispose without shutdown skips shutdown handlers; that path is only for short-lived
    /// validation applications.
    /// </remarks>
    public interface IApplication :
        IDisposable
    {
        IServiceProvider Services { get; }

        Task ShutdownAsync(
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Releases work owned by a service during application shutdown. Handlers run in reverse
    /// registration order; implement <see cref="IShutdownCleanupState"/> to keep ownership of
    /// cleanup that must be retried.
    /// </summary>
    public interface IApplicationShutdownHandler
    {
        Task ShutdownAsync(
            CancellationToken cancellationToken = default);
    }
}
