using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;
using Game.Gameplay;

namespace Game.Mission
{
    internal sealed class MissionResultRepository
    {
        private readonly GamePlayerProgressService _progress;
        private readonly PlayerProgressSession _session;
        private readonly int _maxAttempts;

        public MissionResultRepository(GamePlayerProgressService progress,
            MissionCommitRetryConfig retry = null)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _session = progress.Session;
            _maxAttempts = (retry ?? new MissionCommitRetryConfig()).MaxAttempts;
        }

        internal async Task<MissionResult> RecordAsync(MissionSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            if (!snapshot.IsCompleted)
            {
                throw new ArgumentException("Only completed missions can be recorded.", nameof(snapshot));
            }
            using (GamePlayerProgressService.Operation operation = _progress.AcquireOperation(_session))
            {
                for (int attempt = 0; attempt < _maxAttempts; attempt++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    PlayerProgressDraft draft = _session.BeginEdit();
                    MissionResultData data = draft.Read(MissionProgressDefinitions.Results);
                    data.LastSequence = checked(data.LastSequence + 1);
                    if (snapshot.IsSuccessful)
                    {
                        data.BestRemainingSeconds = Math.Max(data.BestRemainingSeconds, snapshot.RemainingSeconds);
                    }
                    MissionResult result = new MissionResult(data.LastSequence, snapshot, data.BestRemainingSeconds);
                    draft.Set(MissionProgressDefinitions.Results, data);
                    PlayerProgressCommitResult commit = await operation.CommitAsync(draft, true, cancellationToken);
                    if (commit.Success)
                    {
                        return result;
                    }
                    if (commit.Status != PlayerProgressCommitStatus.StaleDraft)
                    {
                        throw new InvalidOperationException($"Mission commit rejected: {commit.Status}.");
                    }
                }
                throw new InvalidOperationException("Progress changed repeatedly; retry recording the mission.");
            }
        }
    }
}
