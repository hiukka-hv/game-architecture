using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    /// <summary>Reads one feature's obsolete saves into the shared guest progress draft.</summary>
    public interface IPlayerProgressLegacyImporter
    {
        /// <summary>Returns true when legacy data was staged, or false when no legacy data exists.</summary>
        Task<bool> StageAsync(PlayerProgressDraft draft, ISaveService save,
            IVersionedSaveService versionedSave, CancellationToken cancellationToken = default);
    }
}
