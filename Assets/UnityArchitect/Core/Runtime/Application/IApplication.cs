using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Core.Application
{
    public interface IApplication :
        IDisposable
    {
        IServiceProvider Services { get; }

        Task ShutdownAsync(
            CancellationToken cancellationToken = default);
    }

    public interface IApplicationShutdownHandler
    {
        Task ShutdownAsync(
            CancellationToken cancellationToken = default);
    }
}
