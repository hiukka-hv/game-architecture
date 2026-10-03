using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Gameplay
{
    // The only reader of the two obsolete keys. It never writes or deletes the originals.
    internal sealed class MissionLegacyProgressImporter
    {
        internal const string ResultKey = "gameplay_mission_best";
        internal const string RewardKey = "gameplay_mission_rewards";
        private readonly GamePlayerProgressService _progress;
        private readonly ISaveService _legacy;
        private readonly IVersionedSaveService _versioned;

        public MissionLegacyProgressImporter(GamePlayerProgressService progress,
            ISaveService legacy, IVersionedSaveService versioned)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _legacy = legacy ?? throw new ArgumentNullException(nameof(legacy));
            _versioned = versioned ?? throw new ArgumentNullException(nameof(versioned));
        }

        public async Task ImportAsync(bool confirmed, CancellationToken cancellationToken = default)
        {
            if (!confirmed)
            {
                throw new InvalidOperationException("Confirm ownership of the old local data before importing.");
            }
            PlayerProgressSession session = _progress.Session;
            using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(session))
            {
                PlayerProgressDraft draft = session.BeginEdit();
                if (session.Profile.Kind != PlayerProgressProfileKind.Guest || session.Revision != 1 ||
                    session.DurableCheckpoint.Revision != 1 ||
                    draft.Read(LegacyProgressImportData.Definition).Imported)
                {
                    throw new InvalidOperationException("Legacy import requires an untouched local guest profile.");
                }
                SaveLoadResult<MissionResultData> results =
                    await _legacy.TryLoadAsync<MissionResultData>(ResultKey, cancellationToken);
                VersionedSaveLoadResult<MissionRewardData> rewards =
                    await _versioned.TryLoadAsync<MissionRewardData>(RewardKey, 1, cancellationToken);
                if (results.Status == SaveLoadStatus.NotFound && rewards.Status == VersionedSaveLoadStatus.NotFound)
                {
                    throw new InvalidOperationException("No legacy mission data was found.");
                }
                if ((results.Status != SaveLoadStatus.Succeeded && results.Status != SaveLoadStatus.NotFound) ||
                    (rewards.Status != VersionedSaveLoadStatus.Succeeded &&
                     rewards.Status != VersionedSaveLoadStatus.NotFound) ||
                    results.Success && results.Value == null || rewards.Success && rewards.Value == null)
                {
                    throw new InvalidOperationException("Legacy data is unreadable or uses an unsupported schema.");
                }
                draft.Set(MissionProgressDefinitions.Results, results.Value ?? new MissionResultData());
                draft.Set(MissionProgressDefinitions.Rewards, rewards.Value ?? new MissionRewardData());
                draft.Set(LegacyProgressImportData.Definition, new LegacyProgressImportData { Imported = true });
                PlayerProgressCommitResult result = await operation.CommitAsync(draft, true, cancellationToken);
                if (!result.Success)
                {
                    throw new InvalidOperationException($"Legacy import rejected: {result.Status}. " +
                        result.Preparation?.Error);
                }
            }
        }
    }
}
