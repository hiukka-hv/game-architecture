using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LevelFlow
{
    /// <summary>Owns one route's attempts. Call commands on the game's owning thread.</summary>
    public abstract class LevelFlowBase
    {
        private readonly ILevelProgression _progression;
        private readonly ILevelRevive _revive;
        private CancellationTokenSource _operation;
        private TaskCompletionSource<bool> _operationEnded;
        private TaskCompletionSource<bool> _exit;
        private LevelSelection _loadingSelection;
        private LevelSelection _next;

        protected LevelFlowBase(ILevelProgression progression, ILevelRevive revive = null)
        {
            _progression = progression ?? throw new ArgumentNullException(nameof(progression));
            _revive = revive;
        }

        public LevelFlowState State { get; private set; }
        public LevelRun Run { get; private set; }
        public bool HasNext => State == LevelFlowState.Won && _next != null;

        public Task<bool> StartAsync(LevelSelection selection, CancellationToken token = default)
        {
            if (selection == null)
            {
                throw new ArgumentNullException(nameof(selection));
            }

            return State == LevelFlowState.Idle
                ? ExecuteAsync(ct => LoadAsync(selection, ct), token)
                : Task.FromResult(false);
        }

        /// <summary>
        /// Replaces the current attempt with another level, for example the next one after a loss or a level the
        /// player picked. Allowed while playing or after an outcome, a win that could not be saved included; the
        /// current attempt is released first.
        /// </summary>
        public Task<bool> PlayAsync(LevelSelection selection, CancellationToken token = default)
        {
            if (selection == null)
            {
                throw new ArgumentNullException(nameof(selection));
            }

            return CanReplaceRun ? ExecuteAsync(ct => LoadAsync(selection, ct), token) : Task.FromResult(false);
        }

        /// <summary>
        /// Starts the current level again as a new attempt, for example from a pause or result screen. Allowed in
        /// the same states as <see cref="PlayAsync"/>; the current attempt is released first.
        /// </summary>

        private bool CanReplaceRun => State == LevelFlowState.Playing || State == LevelFlowState.Won ||
            State == LevelFlowState.WinPendingSave || State == LevelFlowState.Lost ||
            State == LevelFlowState.LoadFailed;

        public Task<bool> NextAsync(CancellationToken token = default)
        {
            return HasNext ? ExecuteAsync(ct => LoadAsync(_next, ct), token) : Task.FromResult(false);
        }

        public Task<bool> RetryAsync(CancellationToken token = default)
        {
            return CanReplaceRun
                ? ExecuteAsync(ct => LoadAsync(_loadingSelection, ct), token)
                : Task.FromResult(false);
        }

        public Task<bool> ReportWinAsync(Guid runId, CancellationToken token = default)
        {
            return State == LevelFlowState.Playing && Run.Id == runId
                ? ExecuteAsync(SaveWinAsync, token)
                : Task.FromResult(false);
        }

        public Task<bool> RetryWinSaveAsync(CancellationToken token = default)
        {
            return State == LevelFlowState.WinPendingSave
                ? ExecuteAsync(SaveWinAsync, token)
                : Task.FromResult(false);
        }

        public bool ReportLose(Guid runId)
        {
            if (_exit != null || _operation != null || State != LevelFlowState.Playing || Run.Id != runId)
            {
                return false;
            }

            State = _revive != null && _revive.CanRevive(Run)
                ? LevelFlowState.AwaitingRevive : LevelFlowState.Lost;
            return true;
        }

        public bool DeclineRevive()
        {
            if (_exit != null || _operation != null || State != LevelFlowState.AwaitingRevive)
            {
                return false;
            }

            State = LevelFlowState.Lost;
            return true;
        }

        public Task<bool> ReviveAsync(CancellationToken token = default)
        {
            return State == LevelFlowState.AwaitingRevive
                ? ExecuteAsync(ReviveCoreAsync, token)
                : Task.FromResult(false);
        }

        public Task ExitAsync()
        {
            if (_exit != null)
            {
                return _exit.Task;
            }

            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _exit = completion;
            _ = ExitCoreAsync(completion);
            return completion.Task;
        }

        private async Task ExitCoreAsync(TaskCompletionSource<bool> completion)
        {
            try
            {
                Task pending = _operationEnded?.Task;
                _operation?.Cancel();
                if (pending != null)
                {
                    await pending;
                }

                await ReleaseAsync();
                _next = null;
                _loadingSelection = null;
                State = LevelFlowState.Idle;
                completion.SetResult(true);
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
            finally
            {
                _exit = null;
            }
        }

        protected abstract Task PrepareLevelAsync(LevelRun run, CancellationToken token);
        protected abstract void BeginGameplay(LevelRun run);
        protected abstract Task ReleaseGameplayAsync(LevelRun run);

        private async Task<bool> ExecuteAsync(
            Func<CancellationToken, Task<bool>> command, CancellationToken token)
        {
            if (_exit != null || _operation != null)
            {
                return false;
            }

            token.ThrowIfCancellationRequested();
            using (var operation = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _operation = operation;
                _operationEnded = ended;
                try
                {
                    return await command(operation.Token);
                }
                finally
                {
                    _operation = null;
                    _operationEnded = null;
                    ended.SetResult(true);
                }
            }
        }

        private async Task<bool> LoadAsync(LevelSelection selection, CancellationToken token)
        {
            _loadingSelection = selection;
            State = LevelFlowState.Loading;
            try
            {
                await ReleaseAsync();
                Run = new LevelRun(selection);
                _next = null;
                token.ThrowIfCancellationRequested();
                await PrepareLevelAsync(Run, token);
                token.ThrowIfCancellationRequested();
                BeginGameplay(Run);
                State = LevelFlowState.Playing;
                return true;
            }
            catch (Exception loadFailure)
            {
                State = LevelFlowState.LoadFailed;
                try
                {
                    await ReleaseAsync();
                }
                catch (Exception cleanupFailure)
                {
                    throw new AggregateException(loadFailure, cleanupFailure);
                }

                throw;
            }
        }

        private async Task<bool> SaveWinAsync(CancellationToken token)
        {
            State = LevelFlowState.SavingWin;
            try
            {
                _next = await _progression.CommitWinAsync(Run, token);
                State = LevelFlowState.Won;
                return true;
            }
            catch
            {
                State = LevelFlowState.WinPendingSave;
                throw;
            }
        }

        private async Task<bool> ReviveCoreAsync(CancellationToken token)
        {
            if (!_revive.CanRevive(Run))
            {
                State = LevelFlowState.Lost;
                return false;
            }

            State = LevelFlowState.Reviving;
            try
            {
                bool restored = await _revive.TryReviveAsync(Run, token);
                State = restored ? LevelFlowState.Playing : LevelFlowState.AwaitingRevive;
                return restored;
            }
            catch
            {
                State = LevelFlowState.AwaitingRevive;
                throw;
            }
        }

        private async Task ReleaseAsync()
        {
            if (Run != null)
            {
                await ReleaseGameplayAsync(Run);
                Run = null;
            }
        }
    }
}
