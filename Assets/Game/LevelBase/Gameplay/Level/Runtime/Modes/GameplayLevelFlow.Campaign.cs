using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    public sealed partial class GameplayLevelFlow
    {
        private readonly ILevelCampaign _campaign;
        private readonly LevelPrefabCache _prefabs;

        public ILevelCampaign Campaign => _campaign;

        public bool CanSkip => State == LevelFlowState.Lost && _campaign != null && _campaign.AdvancesOnLoss;

        public Task<bool> PlayLevelAsync(int number, CancellationToken token = default)
        {
            LevelSelection selection = _campaign?.Preview(number);
            return selection == null ? Task.FromResult(false) : PlayAsync(selection, token);
        }

        public async Task<bool> PlayLevelAsCurrentAsync(int number, CancellationToken token = default)
        {
            LevelSelection selection = _campaign?.Preview(number);
            if (selection == null)
            {
                return false;
            }

            if (_campaign is ILevelCampaignCurrent current)
            {
                await current.SetCurrentAsync(number, token);
            }

            return await PlayAsync(selection, token);
        }

        public async Task<bool> SkipAsync(CancellationToken token = default)
        {
            if (!CanSkip)
            {
                return false;
            }

            LevelSelection next = await _campaign.CommitLossAsync(Run, token);
            return next != null && await PlayAsync(next, token);
        }

        public void ReleasePreload() => _prefabs.Release();

        private void KeepPlaying(LevelRun run) => _prefabs.KeepPlaying(run.Selection.ContentKey);

        private void PreloadNext(LevelRun run)
        {
            LevelSelection next = _campaign?.Preview(run.Selection.Number + 1);
            if (next != null)
            {
                _prefabs.PreloadNext(next.ContentKey);
            }
        }
    }
}
