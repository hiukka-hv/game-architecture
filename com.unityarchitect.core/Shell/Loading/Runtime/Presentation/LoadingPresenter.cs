using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Loading
{
    public sealed class LoadingPresenter : Presenter<LoadingView>, ILoadingPresentation
    {
        private readonly ILoadingFlowHost _flowHost;
        private readonly IGameFlowProgress _progress;
        private readonly CancellationTokenSource _lifetimeSource = new CancellationTokenSource();
        private int _pendingAnimations;
        private SynchronizationContext _progressContext;
        private int _presentationThreadId;
        private int _progressDispatchPending;
        private volatile bool _tearingDown;
        private bool _teardownFinished;

        public LoadingPresenter(LoadingView view, ILoadingFlowHost flowHost, IGameFlowProgress progress) : base(view)
        {
            _flowHost = flowHost ?? throw new ArgumentNullException(nameof(flowHost));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        }

        protected override void OnInitialize()
        {
            _presentationThreadId = Thread.CurrentThread.ManagedThreadId;
            _progressContext = SynchronizationContext.Current;
            View.Hide();
            _progress.Changed += OnProgressChanged;
            OnProgressChanged();
            _flowHost.Attach(this);
        }

        protected override void OnDispose()
        {
            if (_tearingDown)
            {
                return;
            }

            _tearingDown = true;
            List<Exception> failures = new List<Exception>();
            try
            {
                _progress.Changed -= OnProgressChanged;
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }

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
                throw new AggregateException("Loading presentation teardown failed.", failures);
            }
        }

        private void OnProgressChanged()
        {
            if (_tearingDown)
            {
                return;
            }

            if (Thread.CurrentThread.ManagedThreadId == _presentationThreadId)
            {
                ApplyGameFlowProgress();
                return;
            }

            if (Interlocked.Exchange(ref _progressDispatchPending, 1) != 0)
            {
                return;
            }

            try
            {
                if (_progressContext != null)
                {
                    _progressContext.Post(DeliverQueuedProgress, null);
                }
                else
                {
                    DeliverOnMainThreadAsync().Forget();
                }
            }
            catch (Exception)
            {
                Interlocked.Exchange(ref _progressDispatchPending, 0);
                throw;
            }
        }

        private void DeliverQueuedProgress(object state)
        {
            if (!_tearingDown && Thread.CurrentThread.ManagedThreadId != _presentationThreadId)
            {
                DeliverOnMainThreadAsync().Forget();
                return;
            }

            CompleteProgressDispatch();
        }

        private async UniTask DeliverOnMainThreadAsync()
        {
            try
            {
                await UniTask.SwitchToMainThread();
            }
            catch (Exception exception)
            {
                Interlocked.Exchange(ref _progressDispatchPending, 0);
                UnityEngine.Debug.LogException(exception);
                return;
            }

            CompleteProgressDispatch();
        }

        private void CompleteProgressDispatch()
        {
            Interlocked.Exchange(ref _progressDispatchPending, 0);
            if (_tearingDown || Thread.CurrentThread.ManagedThreadId != _presentationThreadId)
            {
                return;
            }

            try
            {
                ApplyGameFlowProgress();
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception);
            }
        }

        private void ApplyGameFlowProgress()
        {
            if (_tearingDown || View == null)
            {
                return;
            }

            GameFlowDisplayProgressSnapshot snapshot = _progress.GetDisplaySnapshot();
            SetProgress(snapshot.OverallProgress);
        }

        public void SetProgress(float progress, string messageLocalizationKey = null)
        {
            if (!_tearingDown && View != null)
            {
                View.SetProgress(progress, messageLocalizationKey);
            }
        }

        public UniTask ShowAsync(CancellationToken cancellationToken = default) => AnimateAsync(true, cancellationToken);
        public UniTask HideAsync(CancellationToken cancellationToken = default) => AnimateAsync(false, cancellationToken);

        private async UniTask AnimateAsync(bool show, CancellationToken cancellationToken)
        {
            CancellationToken lifetimeToken = BeginAnimation(cancellationToken);
            try
            {
                if (show)
                {
                    await View.ShowAsync(cancellationToken, lifetimeToken);
                }
                else
                {
                    await View.HideAsync(cancellationToken, lifetimeToken);
                }

                lifetimeToken.ThrowIfCancellationRequested();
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
