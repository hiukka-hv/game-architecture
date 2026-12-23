using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Persistent
{
    /// <summary>Refreshes Remote Config when the app returns after a long time in the background.</summary>
    /// <remarks>
    /// Remote Config is fetched at startup. A player who leaves the app in the
    /// background for days would otherwise keep that snapshot, so on resume
    /// after <see cref="RefreshAfterHours"/> (Firebase's production minimum
    /// fetch interval) a refresh is queued. New values write straight to
    /// gameplay Variables, so the refresh waits for a safe point: the menu
    /// route, not navigating, and online (Firebase: activate where values do
    /// not cause dramatic changes; avoid frequent fetches). A queued refresh
    /// checks those conditions once per frame until it runs.
    /// </remarks>
    internal sealed class RemoteConfigResumeRefresher : ISceneServiceLifetime
    {
        internal const double RefreshAfterHours = 12d;

        private readonly IRemoteConfigService _remoteConfig;
        private readonly IUnityLifecycle _lifecycle;
        private readonly Func<bool> _isSafePoint;
        private readonly Func<DateTime> _utcNow;
        private readonly ILogService _log;

        private CancellationTokenSource _lifetime;
        private DateTime _lastRefreshUtc;
        private bool _pending;
        private bool _polling;
        private Task _refresh;
        private Task _shutdown;

        public RemoteConfigResumeRefresher(
            IRemoteConfigService remoteConfig,
            IUnityLifecycle lifecycle,
            Func<bool> isSafePoint,
            ILogService logging,
            Func<DateTime> utcNow = null)
        {
            _remoteConfig = remoteConfig ?? throw new ArgumentNullException(nameof(remoteConfig));
            _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
            _isSafePoint = isSafePoint ?? throw new ArgumentNullException(nameof(isSafePoint));
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _log = (logging ?? throw new ArgumentNullException(nameof(logging)))
                .For<RemoteConfigResumeRefresher>();
        }

        internal bool IsPending => _pending;

        private bool IsRefreshing => _refresh != null && !_refresh.IsCompleted;

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_shutdown != null && !_shutdown.IsCompleted)
            {
                throw new InvalidOperationException("Remote Config shutdown is still running.");
            }

            if (_lifetime != null || !_remoteConfig.HasRemoteSource)
            {
                return UniTask.CompletedTask;
            }

            // Startup GameFlow fetches during this same loading screen.
            _lastRefreshUtc = _utcNow();
            _shutdown = null;
            _lifetime = new CancellationTokenSource();
            _lifecycle.PauseChanged += OnPauseChanged;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_shutdown != null)
            {
                return _shutdown.AsUniTask();
            }

            CancellationTokenSource lifetime = _lifetime;
            if (lifetime == null)
            {
                return UniTask.CompletedTask;
            }

            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
            _lifetime = null;
            _pending = false;
            Task refresh = _refresh;
            _refresh = null;
            _ = CompleteShutdownAsync(lifetime, refresh, completion);
            return completion.Task.AsUniTask();
        }

        private async Task CompleteShutdownAsync(CancellationTokenSource lifetime, Task refresh, TaskCompletionSource<bool> completion)
        {
            System.Collections.Generic.List<Exception> failures = new System.Collections.Generic.List<Exception>();
            try
            {
                _lifecycle.PauseChanged -= OnPauseChanged;
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                StopPolling();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                lifetime.Cancel();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                if (refresh != null)
                {
                    await refresh;
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
            finally
            {
                lifetime.Dispose();
            }

            if (failures.Count == 0)
            {
                completion.TrySetResult(true);
            }
            else
            {
                completion.TrySetException(new AggregateException("Remote Config shutdown failed.", failures));
            }
        }

        internal void OnResumed()
        {
            if (_lifetime == null || _pending || IsRefreshing)
            {
                return;
            }

            // Wall clock: Android's monotonic clock does not advance while
            // the device sleeps, and background time is what matters here.
            TimeSpan elapsed = _utcNow() - _lastRefreshUtc;
            if (elapsed < TimeSpan.FromHours(RefreshAfterHours) &&
                elapsed >= TimeSpan.Zero)
            {
                return;
            }

            _pending = true;
            TryStart();
            if (_pending)
            {
                StartPolling();
            }
        }

        internal void TryStart()
        {
            CancellationTokenSource lifetime = _lifetime;
            if (!_pending || lifetime == null || IsRefreshing || !_isSafePoint() || !ReferenceEquals(lifetime, _lifetime))
            {
                return;
            }

            CancellationToken token = lifetime.Token;
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _refresh = completion.Task;
            _pending = false;
            _ = CompleteRefreshAsync(token, completion);
        }

        private async Task CompleteRefreshAsync(CancellationToken token, TaskCompletionSource<bool> completion)
        {
            try
            {
                StopPolling();
                _lastRefreshUtc = _utcNow();
                token.ThrowIfCancellationRequested();
                await RefreshAsync(token);
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private void OnPauseChanged(bool paused)
        {
            if (!paused)
            {
                OnResumed();
            }
        }

        private void StartPolling()
        {
            if (!_polling)
            {
                _polling = true;
                _lifecycle.Updated += TryStart;
            }
        }

        private void StopPolling()
        {
            if (_polling)
            {
                _polling = false;
                _lifecycle.Updated -= TryStart;
            }
        }

        private async Task RefreshAsync(CancellationToken cancellationToken)
        {
            try
            {
                await _remoteConfig.RefreshAsync(cancellationToken);
                if (!string.IsNullOrEmpty(_remoteConfig.LastError))
                {
                    _log.Warning(_remoteConfig.LastError);
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _log.Warning(
                    "Remote Config resume refresh kept the current values.",
                    exception);
            }
        }
    }
}
