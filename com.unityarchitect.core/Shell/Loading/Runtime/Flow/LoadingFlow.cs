using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Game.Loading
{
    internal sealed partial class LoadingFlow :
        ILoadingFlow,
        ILoadingFlowHost,
        IDisposable
    {
        private readonly LoadingConfig _config;
        private readonly object _stateLock;
        private readonly SemaphoreSlim _operationGate;
        private readonly CancellationTokenSource _shutdownSource;

        private ILoadingPresentation _presentation;

        private UniTaskCompletionSource _presentationSource;
        private bool _presentationReady;
        private long _progressRevision;

        private volatile bool _disposed;
        private int _pendingOperationCount;
        private bool _shutdownCancellationIssued;
        private bool _resourcesDisposed;
        private bool _shown;
        private long _shownAtTimestamp;
        private bool _hasReportedProgress;
        private float _reportedProgress;
        private string _reportedMessage;

        public LoadingFlow(LoadingConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _config.Validate();

            _stateLock = new object();
            _operationGate = new SemaphoreSlim(1, 1);
            _shutdownSource = new CancellationTokenSource();
            _presentationSource = new UniTaskCompletionSource();
        }

        public void Attach(ILoadingPresentation presentation)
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

                    throw new InvalidOperationException("A loading presentation is already attached.");
                }

                _presentation = presentation;
                attachment = _presentationSource;
            }

            try
            {
                CompleteAttachment(presentation, attachment);
            }
            catch
            {
                UniTaskCompletionSource invalidated = null;
                lock (_stateLock)
                {
                    if (ReferenceEquals(_presentationSource, attachment) && ReferenceEquals(_presentation, presentation))
                    {
                        invalidated = ClearAttachmentLocked();
                    }
                }

                invalidated?.TrySetResult();
                throw;
            }

            attachment.TrySetResult();
        }

        private void CompleteAttachment(ILoadingPresentation presentation, UniTaskCompletionSource attachment)
        {
            while (true)
            {
                long revision;
                bool hasProgress;
                float progress;
                string message;
                lock (_stateLock)
                {
                    ThrowIfDisposed();
                    if (!ReferenceEquals(_presentationSource, attachment) || !ReferenceEquals(_presentation, presentation))
                    {
                        throw new InvalidOperationException("Loading presentation was detached while it was being attached.");
                    }

                    revision = _progressRevision;
                    hasProgress = _hasReportedProgress;
                    progress = _reportedProgress;
                    message = _reportedMessage;
                }

                if (hasProgress)
                {
                    presentation.SetProgress(progress, message);
                }

                lock (_stateLock)
                {
                    ThrowIfDisposed();
                    if (!ReferenceEquals(_presentationSource, attachment) || !ReferenceEquals(_presentation, presentation))
                    {
                        throw new InvalidOperationException("Loading presentation was detached while it was being attached.");
                    }

                    if (revision == _progressRevision)
                    {
                        _presentationReady = true;
                        return;
                    }
                }
            }
        }

        public void Detach(ILoadingPresentation presentation)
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
            _presentationReady = false;
            _shown = false;
            _shownAtTimestamp = 0;
            _presentationSource = new UniTaskCompletionSource();
            return invalidated;
        }

        public async UniTask WaitUntilReadyAsync(CancellationToken cancellationToken = default)
        {
            CancellationTokenSource operationSource = BeginOperation(cancellationToken);
            try
            {
                CancellationToken operationToken = operationSource.Token;
                operationToken.ThrowIfCancellationRequested();
                await WaitForPresentationAsync(operationToken);
                operationToken.ThrowIfCancellationRequested();
            }
            finally
            {
                operationSource.Dispose();
                EndOperation();
            }
        }

        public async UniTask ShowAsync(CancellationToken cancellationToken = default)
        {
            CancellationTokenSource operationSource = BeginOperation(cancellationToken);
            bool ownsGate = false;
            try
            {
                CancellationToken operationToken = operationSource.Token;
                await _operationGate.WaitAsync(operationToken);
                ownsGate = true;
                operationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();

                var ready = await WaitForPresentationAsync(operationToken);
                operationToken.ThrowIfCancellationRequested();
                lock (_stateLock)
                {
                    EnsureCurrentAttachmentLocked(ready.Attachment, "Loading presentation changed before it could be shown.");
                    if (_shown)
                    {
                        return;
                    }
                }

                await ready.Presentation.ShowAsync(operationToken);
                lock (_stateLock)
                {
                    if (!IsCurrentAttachmentLocked(ready.Attachment))
                    {
                        operationToken.ThrowIfCancellationRequested();
                        throw new InvalidOperationException("Loading presentation was detached while it was being shown.");
                    }

                    _shownAtTimestamp = Stopwatch.GetTimestamp();
                    _shown = true;
                }

                operationToken.ThrowIfCancellationRequested();
            }
            finally
            {
                if (ownsGate)
                {
                    _operationGate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        public async UniTask HideAsync(CancellationToken cancellationToken = default)
        {
            CancellationTokenSource operationSource = BeginOperation(cancellationToken);
            bool ownsGate = false;
            try
            {
                CancellationToken operationToken = operationSource.Token;
                await _operationGate.WaitAsync(operationToken);
                ownsGate = true;
                operationToken.ThrowIfCancellationRequested();
                ThrowIfDisposed();

                ILoadingPresentation presentation;
                lock (_stateLock)
                {
                    if (!_shown || _presentation == null)
                    {
                        return;
                    }

                    presentation = _presentation;
                }

                await presentation.HideAsync(operationToken);
                lock (_stateLock)
                {
                    if (ReferenceEquals(_presentation, presentation))
                    {
                        _shown = false;
                        _shownAtTimestamp = 0;
                    }
                }
            }
            finally
            {
                if (ownsGate)
                {
                    _operationGate.Release();
                }

                operationSource.Dispose();
                EndOperation();
            }
        }

        public void ReportProgress(float progress, string message = null)
        {
            ThrowIfDisposed();

            if (float.IsNaN(progress) ||
                float.IsInfinity(progress))
            {
                throw new ArgumentOutOfRangeException(nameof(progress), "Loading progress must be finite.");
            }

            ILoadingPresentation presentation;
            float normalized = Math.Max(0f, Math.Min(1f, progress));

            lock (_stateLock)
            {
                ThrowIfDisposed();
                if (!_hasReportedProgress || _reportedProgress != normalized ||
                    !string.Equals(_reportedMessage, message, StringComparison.Ordinal))
                {
                    _progressRevision++;
                }

                _hasReportedProgress = true;
                _reportedProgress = normalized;
                _reportedMessage = message;
                presentation = _presentationReady ? _presentation : null;
            }

            presentation?.SetProgress(normalized, message);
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
            _operationGate.Dispose();
        }

        private async UniTask<(ILoadingPresentation Presentation, UniTaskCompletionSource Attachment)> WaitForPresentationAsync(
            CancellationToken cancellationToken)
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                UniTaskCompletionSource signal;
                lock (_stateLock)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ThrowIfDisposed();
                    if (_presentationReady)
                    {
                        return (_presentation, _presentationSource);
                    }

                    signal = _presentationSource;
                }

                // A signal identifies one attachment attempt, not a promise that it is still current.
                await signal.Task.AttachExternalCancellation(cancellationToken);
            }
        }

        private bool IsCurrentAttachmentLocked(UniTaskCompletionSource attachment)
        {
            return !_disposed && _presentationReady && ReferenceEquals(_presentationSource, attachment);
        }

        private void EnsureCurrentAttachmentLocked(UniTaskCompletionSource attachment, string message)
        {
            if (!IsCurrentAttachmentLocked(attachment))
            {
                throw new InvalidOperationException(message);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(LoadingFlow));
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
