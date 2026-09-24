using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Save
{
    /// <summary>Enumerates persisted keys without exposing filesystem paths or write access.</summary>
    public interface ISaveInspection
    {
        Task<string[]> ListKeysAsync(CancellationToken cancellationToken = default);
    }
}
