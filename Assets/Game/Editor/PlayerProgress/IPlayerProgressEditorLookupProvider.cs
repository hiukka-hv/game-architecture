using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.Editor
{
    /// <summary>Editor-only project-authorized retrieval; never a player login or a cloud writer.</summary>
    public interface IPlayerProgressEditorLookupProvider : IDisposable
    {
        bool Supports(PlayerProgressCloudConfig cloud);
        string ContextId { get; }
        string UnavailableReason { get; }
        void DrawSettings(PlayerProgressCloudConfig cloud);
        Task<PlayerProgressCloudReadResult> FetchAsync(PlayerProgressCloudConfig cloud, string playerId,
            IMainThreadDispatcher dispatcher, CancellationToken cancellationToken);
    }
}
