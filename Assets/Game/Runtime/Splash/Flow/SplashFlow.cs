using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Splash
{
    internal sealed class SplashFlow : ISplashFlow, ISplashFlowHost, IDisposable
    {
        private readonly object _stateLock = new object();
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource = new CancellationTokenSource();

        private ISplashPresentation _presentation;
        private UniTaskCompletionSource _presentationSource = new UniTaskCompletionSource();
        private volatile bool _disposed;
        private int _pendingOperationCount;
        private bool _shutdownCancellationIssued;
        private bool _resourcesDisposed;

        public void Attach(ISplashPresentation presentation)
        {
            ThrowIfDisposed();
            if (presentation == null)
            {
                throw new ArgumentNullException(nameof(presentation));
            }

            UniTaskCompletionSource attachment;
            lock (_stateLock)
            {
                ThrowIfDisposed();
                if (_presentation != null)
                {
                    if (ReferenceEquals(_presentation, presentation))
                    {
                        return;
                    }

                    throw new InvalidOperationException("A splash presentation is already attached.");
                }

                _presentation = presentation;
                attachment = _presentationSource;
            }

            attachment.TrySetResult();
        }

        public void Detach(ISplashPresentation presentation)
        {
            if (presentation == null)
            {
                return;
            }

            UniTaskCompletionSource invalidated;
            lock (_stateLock)
            {
                if (_disposed || !ReferenceEquals(_presentation, presentation))
                {
                    return;
                }

                invalidated = ClearAttachmentLocked();
            }

            invalidated.TrySetResult();
        }

        private UniTaskCompletionSource ClearAttachmentLocked()
        {
            UniTaskCompletionSource invalidated = _presentationSource;
            _presentation = null;
            _presentationSource = new UniTaskCompletionSource();
            return invalidated;
        }

        public UniTask PlayEnterAsync(CancellationToken cancellationToken = default)
        {
            return ExecuteAsync((presentation, token) => presentation.PlayEnterAsync(token), cancellationToken);
        }

        public UniTask PlayExitAsync(CancellationToken cancellationToken = default)
        {
            return ExecuteAsync((presentation, token) => presentation.PlayExitAsync(token), cancellationToken);
        }

        private async UniTask ExecuteAsync(Func<ISplashPresentation, CancellationToken, UniTask> action, CancellationToken cancellationToken)
        {
            CancellationTokenSource operationSource = BeginOperation(cancellationToken);
            bool ownsGate = false;
            try
            {
                CancellationToken operationToken = operationSource.Token;
                await _gate.WaitAsync(operationToken).AsUniTask();
                ownsGate = true;
                operationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();

                var ready = await WaitForPresentationAsync(operationToken);
                lock (_stateLock)
                {
                    operationToken.ThrowIfCancellationRequested();
                    EnsureCurrentAttachmentLocked(ready.Attachment);
                }

                await action(ready.Presentation, operationToken);
                lock (_stateLock)
                {
                    operationToken.ThrowIfCancellationRequested();
                    EnsureCurrentAttachmentLocked(ready.Attachment);
                }
            }
            finally
            {
                if (ownsGate)
                {
                    _gate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        private async UniTask<(ISplashPresentation Presentation, UniTaskCompletionSource Attachment)> WaitForPresentationAsync(
            CancellationToken cancellationToken)
        {
            while (true)
            {
                UniTaskCompletionSource signal;
                lock (_stateLock)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    if (_presentation != null)
                    {
                        return (_presentation, _presentationSource);
                    }

                    signal = _presentationSource;
                }

                await signal.Task.AttachExternalCancellation(cancellationToken);
            }
        }

        private void EnsureCurrentAttachmentLocked(UniTaskCompletionSource attachment)
        {
            if (_disposed || _presentation == null || !ReferenceEquals(_presentationSource, attachment))
            {
                throw new InvalidOperationException("Splash presentation changed during the animation operation.");
            }
        }

        private CancellationTokenSource BeginOperation(CancellationToken cancellationToken)
        {
            lock (_stateLock)
            {
                ThrowIfDisposed();
                _pendingOperationCount++;
                try
                {
                    return CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdownSource.Token);
                }
                catch
                {
                    _pendingOperationCount--;
                    throw;
                }
            }
        }

        private void EndOperation()
        {
            bool disposeResources;
            lock (_stateLock)
            {
                _pendingOperationCount--;
                disposeResources = TryClaimResourceDisposalLocked();
            }

            if (disposeResources)
            {
                DisposeResources();
            }
        }

        private bool TryClaimResourceDisposalLocked()
        {
            if (!_disposed || !_shutdownCancellationIssued || _pendingOperationCount != 0 || _resourcesDisposed)
            {
                return false;
            }

            _resourcesDisposed = true;
            return true;
        }

        private void DisposeResources()
        {
            _shutdownSource.Dispose();
            _gate.Dispose();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(SplashFlow));
            }
        }

        public void Dispose()
        {
            UniTaskCompletionSource invalidated;
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                invalidated = ClearAttachmentLocked();
            }

            try
            {
                _shutdownSource.Cancel();
            }
            finally
            {
                invalidated.TrySetResult();
                bool disposeResources;
                lock (_stateLock)
                {
                    _shutdownCancellationIssued = true;
                    disposeResources = TryClaimResourceDisposalLocked();
                }

                if (disposeResources)
                {
                    DisposeResources();
                }
            }
        }
    }
}
