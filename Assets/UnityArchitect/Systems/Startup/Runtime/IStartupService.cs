using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Startup
{
    public interface IStartupService
    {
        bool IsRunning { get; }

        bool IsCompleted { get; }

        Task InitializeAsync(
            CancellationToken cancellationToken = default);
    }
}