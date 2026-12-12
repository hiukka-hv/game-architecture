using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    /// <summary>Read-only cross-player lookup. The cloud owns authorization, identity and wire validation.</summary>
    public interface IPlayerProgressQaLookupProvider
    {
        /// <summary>Opaque, credential-free context; change it when prior results become obsolete.</summary>
        string ContextId { get; }

        /// <summary>Provider-owned prerequisites. Empty permits lookup without assuming a login or endpoint.</summary>
        string UnavailableReason { get; }

        /// <summary>Resolve this provider's Player ID to a complete validated observation; never partial data.</summary>
        Task<PlayerProgressCloudReadResult> FetchAsync(string playerId, CancellationToken cancellationToken);
        /// <summary>Cancel and drain owned work. Repeated calls must be safe.</summary>
        Task CloseAsync();
    }
}
