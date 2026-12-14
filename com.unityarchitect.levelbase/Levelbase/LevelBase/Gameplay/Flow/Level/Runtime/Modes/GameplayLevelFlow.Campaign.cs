using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.Resource;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Campaign navigation of the base flow: play any level by number, move on after a loss when the mode's
    /// catalog says so, and keep the next level's prefab loaded so it opens without a wait.
    /// </summary>
    public sealed partial class GameplayLevelFlow
    {
        private readonly ILevelCampaign _campaign;
        private readonly IResourceService _preloader;
        private IResourceHandle<GameObject> _preloaded;
        private int _preloadVersion;

        public ILevelCampaign Campaign => _campaign;

        /// <summary>True when the current run was lost and the mode moves the player on anyway.</summary>
        public bool CanSkip => State == LevelFlowState.Lost && _campaign != null && _campaign.AdvancesOnLoss;

        /// <summary>Opens player level <paramref name="number"/> of the campaign, replacing the current attempt.</summary>
        public Task<bool> PlayLevelAsync(int number, CancellationToken token = default)
        {
            LevelSelection selection = _campaign?.Preview(number);
            return selection == null ? Task.FromResult(false) : PlayAsync(selection, token);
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

        /// <summary>Releases the preloaded next level; called when the route ends.</summary>
        public void ReleasePreload()
        {
            _preloadVersion++;
            IResourceHandle<GameObject> handle = _preloaded;
            _preloaded = null;
            handle?.Release();
        }

        private void PreloadNext(LevelRun run)
        {
            LevelSelection next = _campaign?.Preview(run.Selection.Number + 1);
            if (_preloader == null || next == null)
            {
                return;
            }

            if (_preloaded != null && _preloaded.Key == next.ContentKey)
            {
                return;
            }

            ReleasePreload();
            _ = PreloadAsync(next.ContentKey, _preloadVersion);
        }

        private async Task PreloadAsync(string key, int version)
        {
            IResourceHandle<GameObject> handle;
            try
            {
                handle = await _preloader.LoadAsync<GameObject>(key, CancellationToken.None);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Preloading level '{key}' failed; it will load when played. {exception.Message}");
                return;
            }

            if (version != _preloadVersion)
            {
                handle.Release();
                return;
            }

            _preloaded = handle;
        }
    }
}
