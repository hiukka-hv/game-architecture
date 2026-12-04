using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Core.Application;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.Logging;

namespace Game.Gameplay
{
    internal sealed partial class GameplayRouteContributor : IGameplayLevels
    {
        private MissionLevelFlow _levelFlow;

        public LevelFlowState State => _levelFlow?.State ?? LevelFlowState.Idle;

        public bool HasNext => _levelFlow?.HasNext == true;

        public Task<bool> RetryAsync() => _levelFlow?.RetryAsync() ?? Task.FromResult(false);

        public Task<bool> NextAsync() => _levelFlow?.NextAsync() ?? Task.FromResult(false);

        private async UniTask<IApplicationRouteLease> OpenLevelAsync(
            GameplayRouteBinding binding, CancellationToken cancellationToken)
        {
            var campaign = new LevelCampaignProgress(binding.SceneContext.LevelProgress, _config.LevelAddress);
            var flow = new MissionLevelFlow(
                campaign, (run, token) => BuildAttemptAsync(binding, run, token));
            IDisposable subscription = _config.MissionSnapshotChannel.Subscribe(
                snapshot => OnMissionSnapshot(flow, snapshot));
            var lease = new LevelRouteLease(flow, subscription, () => ClearFlow(flow));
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

        private void ClearFlow(MissionLevelFlow flow)
        {
            if (ReferenceEquals(_levelFlow, flow))
            {
                _levelFlow = null;
            }
        }

        private async UniTask<IApplicationRouteLease> BuildAttemptAsync(
            GameplayRouteBinding binding, LevelRun run, CancellationToken cancellationToken)
        {
            var owned = new OwnedContent();
            try
            {
                await BuildContentAsync(binding, owned, run.Selection.ContentKey, cancellationToken);
                return owned.CreateLease(_missionSessions);
            }
            catch (Exception preparationException)
            {
                List<Exception> failures = await owned.ReleaseAsync(_missionSessions);
                if (failures.Count > 0)
                {
                    failures.Insert(0, preparationException);
                    throw new AggregateException("Gameplay preparation and cleanup failed.", failures);
                }

                throw;
            }
        }

        private void OnMissionSnapshot(MissionLevelFlow flow, MissionSnapshot snapshot)
        {
            if (!snapshot.IsCompleted || flow.State != LevelFlowState.Playing)
            {
                return;
            }

            if (snapshot.IsSuccessful)
            {
                ReportWinAsync(flow, flow.Run.Id).Forget();
            }
            else
            {
                flow.ReportLose(flow.Run.Id);
            }
        }

        private async UniTaskVoid ReportWinAsync(MissionLevelFlow flow, Guid runId)
        {
            try
            {
                await flow.ReportWinAsync(runId);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                _logging?.Error("Saving level progress failed; the win stays pending.", exception);
            }
        }

        // Releases the flow and its current attempt when route navigation leaves gameplay.
        private sealed class LevelRouteLease : IApplicationRouteLease, IShutdownCleanupState
        {
            private readonly MissionLevelFlow _flow;
            private readonly IDisposable _subscription;
            private readonly Action _released;

            public LevelRouteLease(MissionLevelFlow flow, IDisposable subscription, Action released)
            {
                _flow = flow;
                _subscription = subscription;
                _released = released;
            }

            public bool HasPendingCleanup => _flow.HasPendingCleanup;

            public async UniTask ReleaseAsync(CancellationToken cancellationToken = default)
            {
                _subscription.Dispose();
                await _flow.ExitAsync();
                _released();
            }
        }
    }
}
