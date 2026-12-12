using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.MVP;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Game.Splash
{
    public sealed class SplashPresenter : Presenter<SplashView>, ISplashPresentation
    {
        private readonly ISplashFlowHost _flowHost;
        private readonly SplashConfig _config;
        private readonly CancellationTokenSource _lifetimeSource = new CancellationTokenSource();
        private int _pendingAnimations;
        private bool _tearingDown;
        private bool _teardownFinished;
        private long? _fullyVisibleAt;

        public SplashPresenter(SplashView view, ISplashFlowHost flowHost, SplashConfig config) : base(view)
        {
            _flowHost = flowHost ?? throw new ArgumentNullException(nameof(flowHost));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        protected override void OnInitialize()
        {
            _config.Validate();
            View.ApplyBranding(_config.ApplicationIcon);
            View.Hide();
            _flowHost.Attach(this);
        }

        protected override void OnDispose()
        {
            if (_tearingDown)
            {
                return;
            }

            _tearingDown = true;
            _fullyVisibleAt = null;
            List<Exception> failures = new List<Exception>();
            try
            {
                _lifetimeSource.Cancel();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                _flowHost.Detach(this);
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

            try
            {
                if (View != null)
                {
                    View.Hide();
                }
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
            finally
            {
                CompleteTeardown();
            }

            if (failures.Count > 0)
            {
                throw new AggregateException("Splash presentation teardown failed.", failures);
            }
        }

        public async UniTask PlayEnterAsync(CancellationToken cancellationToken = default)
        {
            CancellationToken lifetimeToken = BeginAnimation(cancellationToken);
            try
            {
                _fullyVisibleAt = null;
                await View.PlayEnterAsync(cancellationToken, lifetimeToken);
                lifetimeToken.ThrowIfCancellationRequested();
                _fullyVisibleAt = Stopwatch.GetTimestamp();
                cancellationToken.ThrowIfCancellationRequested();
            }
            finally
            {
                EndAnimation();
            }
        }

        public async UniTask PlayExitAsync(CancellationToken cancellationToken = default)
        {
            CancellationToken lifetimeToken = BeginAnimation(cancellationToken);
            try
            {
                using (CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken, lifetimeToken, View.GetCancellationTokenOnDestroy()))
                {
                    CancellationToken token = source.Token;
                    token.ThrowIfCancellationRequested();
                    TimeSpan minimumDuration = _config.GetValidatedMinimumDisplayDuration();
                    if (_fullyVisibleAt.HasValue && minimumDuration > TimeSpan.Zero)
                    {
                        double elapsedSeconds = (Stopwatch.GetTimestamp() - _fullyVisibleAt.Value) / (double)Stopwatch.Frequency;
                        if (elapsedSeconds < minimumDuration.TotalSeconds)
                        {
                            TimeSpan remaining = minimumDuration - TimeSpan.FromSeconds(elapsedSeconds);
                            if (remaining > TimeSpan.Zero)
                            {
                                await UniTask.Delay(remaining, DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);
                            }
                        }
                    }

                    token.ThrowIfCancellationRequested();
                    await View.PlayExitAsync(token, lifetimeToken);
                    _fullyVisibleAt = null;
                    token.ThrowIfCancellationRequested();
                }
            }
            finally
            {
                EndAnimation();
            }
        }

        private CancellationToken BeginAnimation(CancellationToken cancellationToken)
        {
            if (_tearingDown || IsDisposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }

            cancellationToken.ThrowIfCancellationRequested();
            CancellationToken lifetimeToken = _lifetimeSource.Token;
            _pendingAnimations++;
            return lifetimeToken;
        }

        private void EndAnimation()
        {
            _pendingAnimations--;
            if (_teardownFinished && _pendingAnimations == 0)
            {
                _lifetimeSource.Dispose();
            }
        }

        private void CompleteTeardown()
        {
            _teardownFinished = true;
            if (_pendingAnimations == 0)
            {
                _lifetimeSource.Dispose();
            }
        }
    }
}
