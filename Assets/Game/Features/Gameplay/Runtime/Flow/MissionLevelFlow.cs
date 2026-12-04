using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Core.Application;
using UnityArchitect.Systems.LevelFlow;

namespace Game.Gameplay
{
    /// <summary>
    /// Runs the mission as the content of a level. Each attempt is one route lease from the contributor, so its
    /// resource ownership and cleanup stay in the lease. Unity main thread only.
    /// </summary>
    internal sealed class MissionLevelFlow : LevelFlowBase
    {
        private readonly Func<LevelRun, CancellationToken, UniTask<IApplicationRouteLease>> _buildAttempt;
        private IApplicationRouteLease _attempt;

        public MissionLevelFlow(
            ILevelProgression progression,
            Func<LevelRun, CancellationToken, UniTask<IApplicationRouteLease>> buildAttempt)
            : base(progression)
        {
            _buildAttempt = buildAttempt ?? throw new ArgumentNullException(nameof(buildAttempt));
        }

        public bool HasPendingCleanup => _attempt is IShutdownCleanupState { HasPendingCleanup: true };

        protected override async Task PrepareLevelAsync(LevelRun run, CancellationToken token)
        {
            _attempt = await _buildAttempt(run, token);
        }

        protected override void BeginGameplay(LevelRun run)
        {
        }

        protected override async Task ReleaseGameplayAsync(LevelRun run)
        {
            IApplicationRouteLease attempt = _attempt;
            if (attempt == null)
            {
                return;
            }

            await attempt.ReleaseAsync();
            _attempt = null;
        }
    }
}
