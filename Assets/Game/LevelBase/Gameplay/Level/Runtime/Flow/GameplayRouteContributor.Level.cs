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

        private readonly LevelTransitionCover _cover = new LevelTransitionCover();

        public Task<bool> RetryAsync() => _levelFlow == null ? Task.FromResult(false) : _cover.RetryAsync(_levelFlow);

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
                _cover.Destroy();
                ClearFlow(flow);
            });
            _levelFlow = flow;
            _cover.Create(_config.LevelTransition, scene);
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

        private void ClearFlow(GameplayLevelFlow flow)
        {
            if (ReferenceEquals(_levelFlow, flow))
            {
                _levelFlow = null;
            }
        }
    }
}
