using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Rewards
{
    /// <summary>
    /// One change to the player's progress, committed and saved as a whole. The edit runs on a fresh draft; when
    /// another change lands first it runs again on the newer data.
    /// </summary>
    internal static class RewardsProgressEdit
    {
        private const int MaxAttempts = 3;

        /// <param name="edit">Changes the draft; returns false to leave progress as it is.</param>
        /// <returns>Whether the edit was committed.</returns>
        public static async Task<bool> RunAsync(GamePlayerProgressService progress,
            Func<PlayerProgressDraft, bool> edit, CancellationToken cancellationToken)
        {
            PlayerProgressSession session = progress.Session
                ?? throw new InvalidOperationException("Player progress is not open.");
            using (GamePlayerProgressService.Operation operation = progress.AcquireOperation(session))
            {
                for (int attempt = 0; attempt < MaxAttempts; attempt++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    PlayerProgressDraft draft = session.BeginEdit();
                    if (!edit(draft))
                    {
                        return false;
                    }

                    PlayerProgressCommitResult commit = await operation.CommitAsync(draft, true, cancellationToken);
                    if (commit.Success)
                    {
                        return true;
                    }

                    if (commit.Status != PlayerProgressCommitStatus.StaleDraft)
                    {
                        throw new InvalidOperationException($"Reward progress was not saved: {commit.Status}.");
                    }
                }
            }

            throw new InvalidOperationException("Progress changed repeatedly; try again.");
        }
    }
}
