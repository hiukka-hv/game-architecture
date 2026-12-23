using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Persistent
{
    public static class PlayerProgressEdit
    {
        private const int MaxAttempts = 3;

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
                        throw new InvalidOperationException($"Player progress was not saved: {commit.Status}.");
                    }
                }
            }

            throw new InvalidOperationException("Progress changed repeatedly; try again.");
        }
    }
}
