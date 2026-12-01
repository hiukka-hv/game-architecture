using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Application
{
    /// <summary>
    /// A built application: its root service provider plus ordered, retry-safe shutdown.
    /// </summary>
    /// <remarks>
    /// Started applications must await <see cref="ShutdownAsync"/> before disposal.
    /// Pending cleanup prevents disposal. Only validation applications may skip shutdown.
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
