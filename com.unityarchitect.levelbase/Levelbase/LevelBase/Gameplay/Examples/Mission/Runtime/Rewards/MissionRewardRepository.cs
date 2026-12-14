using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionRewardRepository
    {
        private readonly GamePlayerProgressService _progress;
        private readonly PlayerProgressSession _session;
        private readonly int _maxAttempts;

        public MissionRewardRepository(GamePlayerProgressService progress,
            MissionCommitRetryConfig retry = null)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _session = progress.Session;
            _maxAttempts = (retry ?? new MissionCommitRetryConfig()).MaxAttempts;
        }

        internal event Action Changed
        {
            add { _progress.Changed += value; }
            remove { _progress.Changed -= value; }
        }

        internal GamePlayerProgressService.Operation AcquireOperation()
        {
            return _progress.AcquireOperation(_session);
        }

        internal MissionRewardData Read(GamePlayerProgressService.Operation operation)
        {
            operation.RequireActive(_session);
            return _session.Read(MissionProgressDefinitions.Rewards);
        }

        internal bool IsRecorded(GamePlayerProgressService.Operation operation, long sequence)
        {
            operation.RequireActive(_session);
            return sequence > 0 && sequence <= _session.Read(MissionProgressDefinitions.Results).LastSequence;
        }

        internal async Task<int> CommitAsync(GamePlayerProgressService.Operation operation,
            long sequence, int coinAmount, CancellationToken cancellationToken = default)
        {
            operation.RequireActive(_session);
            if (sequence <= 0 || coinAmount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sequence), "Reward and sequence must be positive.");
            }
            for (int attempt = 0; attempt < _maxAttempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PlayerProgressDraft draft = _session.BeginEdit();
                MissionRewardData data = draft.Read(MissionProgressDefinitions.Rewards);
                if (sequence > draft.Read(MissionProgressDefinitions.Results).LastSequence)
                {
                    throw new InvalidOperationException("A reward requires a recorded mission.");
                }

                if (sequence <= data.LastClaimedSequence)
                {
                    return data.CoinBalance;
                }
                data.CoinBalance = checked(data.CoinBalance + coinAmount);
                data.LastClaimedSequence = sequence;
                draft.Set(MissionProgressDefinitions.Rewards, data);
                PlayerProgressCommitResult commit = await operation.CommitAsync(draft, true, cancellationToken);
                if (commit.Success)
                {
                    return data.CoinBalance;
                }
                if (commit.Status != PlayerProgressCommitStatus.StaleDraft)
                {
                    throw new InvalidOperationException($"Reward commit rejected: {commit.Status}.");
                }
            }
            throw new InvalidOperationException("Progress changed repeatedly; retry the reward commit.");
        }
    }
}
