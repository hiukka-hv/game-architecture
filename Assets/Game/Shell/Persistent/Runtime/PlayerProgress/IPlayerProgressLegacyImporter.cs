using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    /// <summary>Reads one feature's obsolete saves into the shared guest progress draft.</summary>
    public interface IPlayerProgressLegacyImporter
    {
        /// <summary>Stages feature data and returns false when there is no legacy data.</summary>
        /// <remarks>The caller commits the draft. Leave the original saves intact.</remarks>
        Task<bool> StageAsync(PlayerProgressDraft draft, ISaveService save,
            IVersionedSaveService versionedSave, CancellationToken cancellationToken = default);
    }
}
