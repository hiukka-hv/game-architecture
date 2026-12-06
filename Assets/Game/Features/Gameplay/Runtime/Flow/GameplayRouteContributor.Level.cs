using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Core.Application;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor : IGameplayLevels
    {
        private GameplayLevelFlow _levelFlow;

        public LevelFlowState State => _levelFlow?.State ?? LevelFlowState.Idle;

        public bool HasNext => _levelFlow?.HasNext == true;

        public Task<bool> RetryAsync() => _levelFlow?.RetryAsync() ?? Task.FromResult(false);

        public Task<bool> NextAsync() => _levelFlow?.NextAsync() ?? Task.FromResult(false);

        /// <summary>
        /// Resolves the mode, starts its flow on the bound scene and returns a lease that exits the flow when
        /// navigation leaves gameplay. A failed start releases everything it acquired.
        /// </summary>
        private async UniTask<IApplicationRouteLease> OpenLevelAsync(
            GameplayRouteBinding binding, CancellationToken cancellationToken)
        {
            LevelModeDefinition definition = LevelModeCatalog.Resolve(_config.ModeCatalog);
            LevelMode mode = definition.Mode;
            GameplaySceneContext scene = binding.SceneContext;
            ILevelCampaign campaign = mode.CreateCampaign(new LevelCampaignContext(
                    definition.ModeId, _config.LevelAddress, scene.LevelProgress, _services))
                ?? new LevelCampaignProgress(scene.LevelProgress, _config.LevelAddress);
            var flow = new GameplayLevelFlow(mode, campaign, _unityResources,
                mode.UsesWorldSpace ? null : scene.LevelRoot, scene, _services,
                token => CheckPreparation(binding, token));
            binding.View.SetHudVisible(!mode.UsesOwnHud);
            var lease = new LevelRouteLease(flow, () =>
            {
                binding.View.SetHudVisible(true);
                ClearFlow(flow);
            });
            _levelFlow = flow;
            try
            {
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
            private readonly Action _released;
            private Task _release;
            private bool _finished;

            public LevelRouteLease(GameplayLevelFlow flow, Action released)
            {
                _flow = flow;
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
                try
                {
                    await _flow.ExitAsync();
                    _finished = true;
                    _released();
                    completion.TrySetResult(true);
                }
                catch (Exception exception)
                {
                    if (!_flow.HasPendingCleanup)
                    {
                        _finished = true;
                        _released();
                    }

                    completion.TrySetException(exception as AggregateException
                        ?? new AggregateException("Gameplay content cleanup failed.", exception));
                }
            }
        }
    }
}
