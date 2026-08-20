using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.RemoteConfig
{
    public interface IRemoteConfigSnapshotApplier
    {
        Task ApplyAsync(
            RemoteConfigSnapshot snapshot,
            CancellationToken cancellationToken = default);
    }
}
