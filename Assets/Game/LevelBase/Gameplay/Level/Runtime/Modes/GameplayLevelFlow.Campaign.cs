using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>
    /// Campaign navigation of the base flow: play any level by number, move on after a loss when the mode's
    /// catalog says so; <see cref="LevelPrefabCache"/> keeps the playing and the next level's prefabs loaded, so a
    /// retry and the next level open without loading them again.
    /// </summary>
    public sealed partial class GameplayLevelFlow
    {
        private readonly ILevelCampaign _campaign;
        private readonly LevelPrefabCache _prefabs;

        public ILevelCampaign Campaign => _campaign;

        /// <summary>True when the current run was lost and the mode moves the player on anyway.</summary>
        public bool CanSkip => State == LevelFlowState.Lost && _campaign != null && _campaign.AdvancesOnLoss;

        /// <summary>Opens player level <paramref name="number"/> of the campaign, replacing the current attempt.</summary>
        public Task<bool> PlayLevelAsync(int number, CancellationToken token = default)
        {
            LevelSelection selection = _campaign?.Preview(number);
            return selection == null ? Task.FromResult(false) : PlayAsync(selection, token);
        }

        /// <summary>
        /// Saves player level <paramref name="number"/> as the next one to play, lower than the progress or not, then
        /// opens it. A campaign that cannot move its progress (no <see cref="ILevelCampaignCurrent"/>) only opens it.
        /// </summary>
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

        /// <summary>Saves a lost run as passed and opens the next level, when the mode allows it.</summary>
        public async Task<bool> SkipAsync(CancellationToken token = default)
        {
            if (!CanSkip)
            {
                return false;
            }

            LevelSelection next = await _campaign.CommitLossAsync(Run, token);
            return next != null && await PlayAsync(next, token);
        }

        /// <summary>Releases the kept playing level and the preloaded next one; called when the route ends.</summary>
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
