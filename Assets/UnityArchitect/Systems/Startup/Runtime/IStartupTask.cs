using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Startup
{
    public interface IStartupTask
    {
        int Order { get; }

        Task ExecuteAsync(
            CancellationToken cancellationToken = default);
    }
}