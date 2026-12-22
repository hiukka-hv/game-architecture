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
    /// catalog says so, and keep the playing and the next level's prefabs loaded, so a retry and the next level
    /// open without loading them again.
    /// </summary>
    public sealed partial class GameplayLevelFlow
    {
        private readonly ILevelCampaign _campaign;
        private readonly IResourceService _preloader;
        private IResourceHandle<GameObject> _preloaded;
        private int _preloadVersion;
        private IResourceHandle<GameObject> _kept;
        private int _keptVersion;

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
        public void ReleasePreload()
        {
            ReleaseNext();
            ReleaseKept();
        }

        private void ReleaseNext()
        {
            _preloadVersion++;
            IResourceHandle<GameObject> handle = _preloaded;
            _preloaded = null;
            handle?.Release();
        }

        private void ReleaseKept()
        {
            _keptVersion++;
            IResourceHandle<GameObject> handle = _kept;
            _kept = null;
            handle?.Release();
        }

        // Releasing an attempt drops its instance; without this handle the prefab would unload with it and a retry
        // would load it again. The playing level is already loaded, so keeping it costs no load and no memory.
        private void KeepPlaying(LevelRun run)
        {
            string key = run.Selection.ContentKey;
            if (_preloader == null || string.IsNullOrEmpty(key) || (_kept != null && _kept.Key == key))
            {
                return;
            }

            ReleaseKept();
            _ = KeepAsync(key, _keptVersion);
        }

        private async Task KeepAsync(string key, int version)
        {
            IResourceHandle<GameObject> handle;
            try
            {
                handle = await _preloader.LoadAsync<GameObject>(key, CancellationToken.None);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Keeping level '{key}' loaded failed; a retry loads it again. {exception.Message}");
                return;
            }

            if (version != _keptVersion)
            {
                handle.Release();
                return;
            }

            _kept = handle;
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

            ReleaseNext();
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
