using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Persistent;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Tutorial;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor : IGameplayLevels, ILevelContinuation
    {
        private GameplayLevelFlow _levelFlow;

        public LevelFlowState State => _levelFlow?.State ?? LevelFlowState.Idle;

        public bool HasNext => _levelFlow?.HasNext == true;

        private LevelTransitionFade _transition;

        public Task<bool> RetryAsync() =>
            _levelFlow == null ? Task.FromResult(false) : RetryBehindCoverAsync(_levelFlow, _transition);

        public Task<bool> NextAsync() => _levelFlow?.NextAsync() ?? Task.FromResult(false);

        public int LevelNumber => _levelFlow?.Run?.Selection.Number ?? 0;

        // The campaign Play would open, built from the saved progress without a gameplay scene.
        public int NextLevelNumber
        {
            get
            {
                var progress = GameplayFeatureInstaller.Shared<GamePlayerProgressService>(_services);
                if (progress == null || !progress.IsOpen)
                {
                    return 0;
                }

                LevelModeDefinition definition =
                    LevelModeCatalog.Resolve(_config.ModeCatalog, _modes?.SelectedModeId);
                return CreateCampaign(definition, progress).Continue()?.Number ?? 0;
            }
        }

        public string PausePopupRoute(string fallback) =>
            LevelModeCatalog.Resolve(_config.ModeCatalog, _modes?.SelectedModeId).PausePopupRoute(fallback);

        /// <summary>The attempt being played, or null outside a level.</summary>
        internal LevelSession Session => _levelFlow?.Session;

        public bool CanSkip => _levelFlow?.CanSkip == true;

        public Task<bool> SkipAsync() => _levelFlow?.SkipAsync() ?? Task.FromResult(false);

        public Task<bool> PlayLevelAsync(int number) => _levelFlow?.PlayLevelAsync(number) ?? Task.FromResult(false);

        /// <summary>Opens level <paramref name="number"/> and saves it as the next level to play (debug jumps).</summary>
        internal Task<bool> PlayLevelAsCurrentAsync(int number) =>
            _levelFlow?.PlayLevelAsCurrentAsync(number) ?? Task.FromResult(false);

        public event Action<LevelOutcome> OutcomeSettled;

        /// <summary>
        /// Resolves the mode, starts its flow on the bound scene and returns a lease that exits the flow when
        /// navigation leaves gameplay. A failed start releases everything it acquired.
        /// </summary>
        private async UniTask<IApplicationRouteLease> OpenLevelAsync(
            GameplayRouteBinding binding, CancellationToken cancellationToken)
        {
            LevelModeDefinition definition = LevelModeCatalog.Resolve(_config.ModeCatalog, _modes?.SelectedModeId);
            LevelMode mode = definition.Mode;
            GameplaySceneContext scene = binding.SceneContext;
            ILevelCampaign campaign = CreateCampaign(definition, scene.LevelProgress);
            var flow = new GameplayLevelFlow(mode, campaign, _unityResources,
                mode.UsesWorldSpace ? null : scene.LevelRoot, scene, _services,
                token => CheckPreparation(binding, token));
            flow.WinDelay = definition.WinDelay;
            flow.LoseDelay = definition.LoseDelay;
            (_services.GetService(typeof(ILevelAnalytics)) as ILevelAnalytics)?
                .Attach(flow, LevelAnalyticsContributors(scene));
            if (_services.GetService(typeof(ITutorialService)) is ITutorialService tutorials)
            {
                var routes = _services.GetService(typeof(IApplicationRouteNavigator)) as IApplicationRouteNavigator;
                new LevelTutorialSignals(tutorials, _config.Tutorial,
                    routes != null ? () => routes.IsNavigating : (Func<bool>)null).Attach(flow);
            }

            var rewards = _services.GetService(typeof(ILevelWinRewards)) as ILevelWinRewards;
            if (rewards != null)
            {
                flow.PayOutcome = outcome => rewards.PayAsync(outcome, definition.WinRewards);
            }

            flow.OutcomeSettled += settled => _ = SettleOutcomeAsync(definition, scene, settled);
            var route = new LevelModeRoute(definition.ModeId, scene,
                scene.SceneServices != null ? new GameplayServices(_services, scene.SceneServices) : _services);
            var lease = new LevelRouteLease(flow, () => mode.ExitAsync(route), () =>
            {
                flow.ReleasePreload();
                DestroyTransition();
                ClearFlow(flow);
            });
            _levelFlow = flow;
            CreateTransition(scene);
            try
            {
                await mode.EnterAsync(route, cancellationToken);
                await flow.StartAsync(campaign.Continue(), cancellationToken);
                return lease;
            }
            catch (Exception openFailure)
            {
                try
                {
                    await lease.ReleaseAsync();
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException("Gameplay preparation and cleanup failed.", openFailure, cleanupFailure);
                }

                throw;
            }
        }

        // The gameplay scene's contributors and the application's, each with its parent scopes: a scope's own list
        // hides its parents'.
        private IEnumerable<ILevelAnalyticsContributor> LevelAnalyticsContributors(GameplaySceneContext scene)
        {
            IEnumerable<ILevelAnalyticsContributor> contributors =
                _services.GetServicesFromAllScopes<ILevelAnalyticsContributor>();
            if (scene.SceneServices != null)
            {
                contributors = scene.SceneServices.GetServicesFromAllScopes<ILevelAnalyticsContributor>()
                    .Concat(contributors);
            }

            return contributors.Distinct();
        }

        // The mode's own campaign first, then its level catalog, then the gameplay config's single level.
        private ILevelCampaign CreateCampaign(LevelModeDefinition definition, GamePlayerProgressService progress)
        {
            ILevelCampaign own = definition.Mode.CreateCampaign(new LevelCampaignContext(
                definition.ModeId, _config.LevelAddress, progress, _services));
            if (own != null)
            {
                return own;
            }

            if (definition.Levels == null || definition.Levels.Count == 0)
            {
                return new LevelCampaignProgress(progress, _config.LevelAddress);
            }

            var remote = _services.GetService(typeof(IRemoteConfigService)) as IRemoteConfigService;
            Func<string, string> variant = remote == null ? (Func<string, string>)null
                : key => remote.Current != null && remote.Current.TryGetValue(key, out RemoteConfigValue value) &&
                    value.TryGetString(out string text) ? text : null;
            if (LevelTestOverride.TryGet(out string address))
            {
                return new LevelTestCampaign(definition.ModeId, definition.Levels, address);
            }

            return new LevelCampaign(definition.ModeId, definition.Levels, progress, variant);
        }

        // The level is replaced while the cover hides it; the cover lifts even when the retry fails.
        internal static async Task<bool> RetryBehindCoverAsync(GameplayLevelFlow flow, LevelTransitionFade cover)
        {
            if (cover == null)
            {
                return await flow.ReplayAsync();
            }

            await cover.CoverAsync();
            try
            {
                return await flow.ReplayAsync();
            }
            finally
            {
                if (cover != null)
                {
                    await cover.RevealAsync();
                }
            }
        }

        // One cover per visit, in the gameplay scene so it goes with it.
        private void CreateTransition(GameplaySceneContext scene)
        {
            if (_config.LevelTransition == null || scene == null)
            {
                return;
            }

            _transition = UnityEngine.Object.Instantiate(_config.LevelTransition);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(_transition.gameObject,
                scene.gameObject.scene);
        }

        private void DestroyTransition()
        {
            if (_transition != null && UnityEngine.Application.isPlaying)
            {
                UnityEngine.Object.Destroy(_transition.gameObject);
            }
            else if (_transition != null)
            {
                UnityEngine.Object.DestroyImmediate(_transition.gameObject);
            }

            _transition = null;
        }

        private void ClearFlow(GameplayLevelFlow flow)
        {
            if (ReferenceEquals(_levelFlow, flow))
            {
                _levelFlow = null;
            }
        }

        // Exits the flow when route navigation leaves gameplay. Concurrent calls share one release; a failure that
        // leaves nothing pending is terminal and reported again by later calls.
        private sealed class LevelRouteLease : IApplicationRouteLease, IShutdownCleanupState
        {
            private readonly GameplayLevelFlow _flow;
            private readonly Func<Task> _exitMode;
            private readonly Action _released;
            private Task _release;
            private bool _finished;

            public LevelRouteLease(GameplayLevelFlow flow, Func<Task> exitMode, Action released)
            {
                _flow = flow;
                _exitMode = exitMode;
                _released = released;
            }

            public bool HasPendingCleanup => _flow.HasPendingCleanup;

            public UniTask ReleaseAsync(CancellationToken cancellationToken = default)
            {
                if (_release != null && (!_release.IsCompleted || _finished))
                {
                    return _release.AsUniTask();
                }

                var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _release = completion.Task;
                _ = CompleteAsync(completion);
                return completion.Task.AsUniTask();
            }

            private async Task CompleteAsync(TaskCompletionSource<bool> completion)
            {
                Exception failure = null;
                try
                {
                    await _flow.ExitAsync();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }

                // The mode leaves the route once its last level is gone, even when that release failed for good.
                if (!_flow.HasPendingCleanup)
                {
                    try
                    {
                        await _exitMode();
                    }
                    catch (Exception exception)
                    {
                        failure = failure == null ? exception : new AggregateException(failure, exception);
                    }

                    _finished = true;
                    _released();
                }

                if (failure == null)
                {
                    completion.TrySetResult(true);
                }
                else
                {
                    completion.TrySetException(failure as AggregateException
                        ?? new AggregateException("Gameplay content cleanup failed.", failure));
                }
            }
        }
    }
}
