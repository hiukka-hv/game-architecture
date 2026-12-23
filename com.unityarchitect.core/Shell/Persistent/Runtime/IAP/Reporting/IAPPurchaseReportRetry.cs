using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.Network;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Network;

namespace Game.Persistent.IAP
{
    internal sealed class IAPPurchaseReportRetry : ISceneServiceLifetime
    {
        private const double FirstDelaySeconds = 10d;
        private const double MaximumDelaySeconds = 300d;

        private readonly IAPPurchaseReportQueue _queue;
        private readonly IConnectivityGate _connectivity;
        private readonly IUnityLifecycle _lifecycle;
        private readonly ILogService _logging;
        private readonly Func<int, TimeSpan> _delayOf;
        private readonly SemaphoreSlim _wake = new SemaphoreSlim(0);

        private CancellationTokenSource _lifetime;
        private Task _run;
        private bool _wasOnline;
        private bool _isIdle;
        private bool _wasKept;

        public IAPPurchaseReportRetry(IAPPurchaseReportQueue queue, IConnectivityGate connectivity,
            IUnityLifecycle lifecycle, ILogService logging, Func<int, TimeSpan> delayOf = null)
        {
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _connectivity = connectivity;
            _lifecycle = lifecycle;
            _logging = logging?.For<IAPPurchaseReportRetry>() ?? throw new ArgumentNullException(nameof(logging));
            _delayOf = delayOf ?? DelayOf;
        }

        internal static TimeSpan DelayOf(int attempt) =>
            TimeSpan.FromSeconds(Math.Min(MaximumDelaySeconds, FirstDelaySeconds * Math.Pow(2d, attempt)));

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_lifetime != null)
            {
                return UniTask.CompletedTask;
            }

            _lifetime = new CancellationTokenSource();
            _queue.ReportsLeft += OnReportsLeft;
            if (_connectivity != null)
            {
                _wasOnline = _connectivity.Current.IsOnline;
                _connectivity.Changed += OnConnectivityChanged;
            }

            if (_lifecycle != null)
            {
                _lifecycle.PauseChanged += OnPauseChanged;
            }

            _run = RunAsync(_lifetime.Token);
            return UniTask.CompletedTask;
        }

        public async UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            CancellationTokenSource lifetime = _lifetime;
            if (lifetime == null)
            {
                return;
            }

            _lifetime = null;
            _queue.ReportsLeft -= OnReportsLeft;
            if (_connectivity != null)
            {
                _connectivity.Changed -= OnConnectivityChanged;
            }

            if (_lifecycle != null)
            {
                _lifecycle.PauseChanged -= OnPauseChanged;
            }

            lifetime.Cancel();
            await _run;
            lifetime.Dispose();
        }

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            // The queue is not read yet: treat it as holding reports, so the first attempt follows the first delay.
            int left = 1;
            int attempt = 0;
            try
            {
                while (true)
                {
                    _isIdle = left == 0;
                    TimeSpan wait = _isIdle ? Timeout.InfiniteTimeSpan : _delayOf(attempt);
                    bool woken = await _wake.WaitAsync(wait, cancellationToken);
                    _isIdle = false;
                    if (_wasKept)
                    {
                        // A purchase's own flush just failed: wait the first delay instead of asking again at once.
                        _wasKept = false;
                        left = 1;
                        attempt = 0;
                        continue;
                    }

                    attempt = woken ? 0 : attempt;
                    left = await FlushAsync(cancellationToken);
                    attempt = left == 0 ? 0 : attempt + 1;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
        }

        private async Task<int> FlushAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await _queue.FlushAsync(cancellationToken);
            }
            catch (Exception exception) when (!(exception is OperationCanceledException))
            {
                _logging.Warning("Sending IAP reports failed; they stay queued.", exception);
                return Math.Max(1, _queue.Count);
            }
        }

        private void OnReportsLeft()
        {
            if (_isIdle)
            {
                _wasKept = true;
                Wake();
            }
        }

        // Unknown and Checking are ignored, so a new probe of a working connection is no reconnect.
        private void OnConnectivityChanged(ConnectivitySnapshot snapshot)
        {
            if (snapshot.State == ConnectivityState.Unknown || snapshot.State == ConnectivityState.Checking)
            {
                return;
            }

            bool isReconnect = snapshot.IsOnline && !_wasOnline;
            _wasOnline = snapshot.IsOnline;
            if (isReconnect)
            {
                Wake();
            }
        }

        private void OnPauseChanged(bool paused)
        {
            if (!paused)
            {
                Wake();
            }
        }

        private void Wake()
        {
            if (_wake.CurrentCount == 0)
            {
                _wake.Release();
            }
        }
    }
}
