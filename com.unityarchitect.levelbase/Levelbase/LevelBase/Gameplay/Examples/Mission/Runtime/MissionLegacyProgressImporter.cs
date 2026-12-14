using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;
using Game.Gameplay;

namespace Game.Mission
{
    // The only reader of the two obsolete mission save keys.
    internal sealed class MissionLegacyProgressImporter : IPlayerProgressLegacyImporter
    {
        internal const string ResultKey = "gameplay_mission_best";
        internal const string RewardKey = "gameplay_mission_rewards";

        public async Task<bool> StageAsync(PlayerProgressDraft draft, ISaveService save,
            IVersionedSaveService versionedSave, CancellationToken cancellationToken = default)
        {
            SaveLoadResult<MissionResultData> results =
                await save.TryLoadAsync<MissionResultData>(ResultKey, cancellationToken);
            VersionedSaveLoadResult<MissionRewardData> rewards =
                await versionedSave.TryLoadAsync<MissionRewardData>(RewardKey, 1, cancellationToken);
            if (results.Status == SaveLoadStatus.NotFound && rewards.Status == VersionedSaveLoadStatus.NotFound)
            {
                return false;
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
            return true;
        }
    }
}
