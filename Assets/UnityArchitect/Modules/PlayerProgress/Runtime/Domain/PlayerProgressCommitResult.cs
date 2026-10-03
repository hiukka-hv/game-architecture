using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Expected local outcome. I/O failures and cancellation retain their exception semantics.</summary>
    public sealed class PlayerProgressCommitResult
    {
        internal PlayerProgressCommitResult(PlayerProgressCommitStatus status, long revision,
            PlayerProgressPreparationResult preparation = null, VersionedSaveLoadStatus? loadStatus = null)
        {
            Status = status;
            Revision = revision;
            Preparation = preparation;
            LoadStatus = loadStatus;
        }

        public PlayerProgressCommitStatus Status { get; }
        public bool Success => Status == PlayerProgressCommitStatus.Succeeded ||
            Status == PlayerProgressCommitStatus.Unchanged;
        public long Revision { get; }
        public PlayerProgressPreparationResult Preparation { get; }
        public VersionedSaveLoadStatus? LoadStatus { get; }
    }
}
