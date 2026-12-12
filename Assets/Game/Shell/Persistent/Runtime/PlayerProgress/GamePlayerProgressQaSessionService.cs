using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;

[assembly: InternalsVisibleTo("UnityArchitect.Game.Editor")]

namespace Game.Persistent
{
    /// <summary>Owns local QA copy transitions, not authentication or game-feature policy.</summary>
    internal sealed class GamePlayerProgressQaSessionService : ISceneServiceLifetime
    {
        private readonly GamePlayerProgressService _progress;
        private readonly GamePlayerProgressLoadFlow _load;
        private PlayerProgressProfile _previous;
        private PlayerProgressProfile _copy;
        private bool _isExiting;
        private bool _isStopping;
        private Task _pending = Task.CompletedTask;
        private Task _shutdown;

        internal GamePlayerProgressQaSessionService(GamePlayerProgressService progress,
            GamePlayerProgressLoadFlow load)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _load = load ?? throw new ArgumentNullException(nameof(load));
        }

        internal bool IsBusy => !_pending.IsCompleted;
        internal bool IsActive => _copy != null && _progress.IsOpen &&
            _progress.Session.Profile.StorageKey == _copy.StorageKey;
        internal bool HasPendingReload => _copy != null && _load.HasPendingReload;
        internal PlayerProgressProfile SourceProfile { get; private set; }
        internal string SourceSnapshotId { get; private set; }

        internal Task EnterAsync(IApplicationRouteRestart routes, PlayerProgressProfile source,
            PlayerProgressSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (routes == null)
            {
                throw new ArgumentNullException(nameof(routes));
            }
            if (source == null || source.Kind != PlayerProgressProfileKind.Player || snapshot == null)
            {
                throw new ArgumentException("An observed player profile and complete snapshot are required.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            RequireReady();
            if (_copy != null || _progress.Session.Profile.Kind == PlayerProgressProfileKind.QaCopy)
            {
                throw new InvalidOperationException("Exit or recover the existing QA copy before entering another.");
            }
            _previous = _progress.Session.Profile;
            _copy = new PlayerProgressProfile(_previous.EnvironmentId, _previous.Authority,
                Guid.NewGuid().ToString("N"), PlayerProgressProfileKind.QaCopy);
            SourceProfile = source;
            SourceSnapshotId = snapshot.Id;
            PlayerProgressSnapshot copied = new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), snapshot.Sections);
            return PublishTransition(() => EnterCoreAsync(routes, copied, cancellationToken));
        }

        private async Task EnterCoreAsync(IApplicationRouteRestart routes, PlayerProgressSnapshot snapshot,
            CancellationToken token)
        {
            try
            {
                await _load.LoadQaCopyAsync(routes, _copy, snapshot, token);
            }
            catch
            {
                if (!_load.HasPendingReload && !IsActive)
                {
                    Clear();
                }
                throw;
            }
        }

        internal Task ExitAsync(IApplicationRouteRestart routes, CancellationToken cancellationToken = default)
        {
            if (routes == null)
            {
                throw new ArgumentNullException(nameof(routes));
            }
            cancellationToken.ThrowIfCancellationRequested();
            RequireReady();
            if (_copy == null)
            {
                return Task.CompletedTask;
            }
            _isExiting = true;
            return PublishTransition(() => ExitCoreAsync(routes, cancellationToken));
        }

        private async Task ExitCoreAsync(IApplicationRouteRestart routes, CancellationToken token)
        {
            try
            {
                await _load.SwitchProfileAsync(routes, _previous, token);
                Clear();
            }
            catch
            {
                if (!_load.HasPendingReload)
                {
                    _isExiting = false;
                }
                throw;
            }
        }

        internal Task RetryAsync(CancellationToken cancellationToken = default)
        {
            if (_isStopping || IsBusy || !HasPendingReload)
            {
                throw new InvalidOperationException("There is no recoverable QA transition.");
            }
            return PublishTransition(() => RetryCoreAsync(cancellationToken));
        }

        private async Task RetryCoreAsync(CancellationToken token)
        {
            await _load.RetryAsync(token);
            if (_isExiting)
            {
                Clear();
            }
        }

        private Task PublishTransition(Func<Task> operation)
        {
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending = completion.Task;
            _ = CompleteTransitionAsync(operation, completion);
            return completion.Task;
        }

        private static async Task CompleteTransitionAsync(Func<Task> operation, TaskCompletionSource<bool> completion)
        {
            try
            {
                await operation();
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException exception)
            {
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private void RequireReady()
        {
            if (_isStopping || IsBusy || _load.IsBusy || _load.HasPendingReload || !_progress.CanEditData)
            {
                throw new InvalidOperationException("Finish the current progress transition first.");
            }
            if (_copy != null && !IsActive)
            {
                // Login/profile navigation has already left QA. Never restore its obsolete return profile.
                Clear();
            }
        }

        private void Clear()
        {
            _copy = null;
            _previous = null;
            SourceProfile = null;
            SourceSnapshotId = null;
            _isExiting = false;
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_shutdown == null || _shutdown.IsFaulted)
            {
                _isStopping = true;
                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _shutdown = completion.Task;
                _ = CompleteTransitionAsync(ShutdownCoreAsync, completion);
            }
            return _shutdown.AsUniTask();
        }

        private async Task ShutdownCoreAsync()
        {
            _isStopping = true;
            try
            {
                await _pending;
            }
            catch (Exception)
            {
                // Route/progress owners retain any interrupted transition; shutdown still restores startup intent.
            }
            if (_previous != null && (IsActive || HasPendingReload))
            {
                await _progress.RememberStartupProfileAsync(_previous);
            }
            Clear();
        }
    }
}
