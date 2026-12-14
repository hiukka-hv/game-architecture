using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    /// <summary>Enumerates persisted and recoverable backup keys without exposing paths or changing stored files.</summary>
    public interface ISaveInspection
    {
        Task<string[]> ListKeysAsync(CancellationToken cancellationToken = default);
    }
}
