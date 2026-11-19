using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Splash
{
    internal sealed class SplashFlow :
        ISplashFlow,
        ISplashFlowHost,
        IDisposable
    {
        private readonly object _stateLock =
            new object();

        private readonly SemaphoreSlim _gate =
            new SemaphoreSlim(1, 1);

        private readonly CancellationTokenSource _shutdownSource =
            new CancellationTokenSource();

        private ISplashPresentation _presentation;

        private UniTaskCompletionSource<ISplashPresentation>
            _presentationSource =
                CreatePresentationSource();

        private volatile bool _disposed;

        public void Attach(
            ISplashPresentation presentation)
        {
            ThrowIfDisposed();

            if (presentation == null)
            {
                throw new ArgumentNullException(nameof(presentation));
            }

            lock (_stateLock)
            {
                ThrowIfDisposed();

                if (_presentation != null &&
                    !ReferenceEquals(_presentation, presentation))
                {
                    throw new InvalidOperationException(
                        "A splash presentation is already attached.");
                }

                _presentation = presentation;
                _presentationSource.TrySetResult(presentation);
            }
        }

        public void Detach(
            ISplashPresentation presentation)
        {
            if (_disposed || presentation == null)
            {
                return;
            }

            lock (_stateLock)
            {
                if (!ReferenceEquals(
                        _presentation,
                        presentation))
                {
                    return;
                }

                _presentation = null;
                _presentationSource =
                    CreatePresentationSource();
            }
        }

        public UniTask PlayEnterAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteAsync(
                (presentation, operationToken) =>
                    presentation.PlayEnterAsync(
                        operationToken),
                cancellationToken);
        }

        public UniTask PlayExitAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteAsync(
                (presentation, operationToken) =>
                    presentation.PlayExitAsync(
                        operationToken),
                cancellationToken);
        }

        private async UniTask ExecuteAsync(
            Func<ISplashPresentation, CancellationToken, UniTask> action,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            using (CancellationTokenSource operationSource =
                   CreateOperationSource(cancellationToken))
            {
                CancellationToken operationToken =
                    operationSource.Token;

                await _gate
                    .WaitAsync(operationToken)
                    .AsUniTask();

                try
                {
                    ThrowIfDisposed();

                    ISplashPresentation presentation =
                        await WaitForPresentationAsync(
                            operationToken);

                    await action(
                        presentation,
                        operationToken);
                }
                finally
                {
                    _gate.Release();
                }
            }
        }

        private CancellationTokenSource CreateOperationSource(
            CancellationToken cancellationToken)
        {
            lock (_stateLock)
            {
                ThrowIfDisposed();

                return CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken,
                    _shutdownSource.Token);
            }
        }

        private UniTask<ISplashPresentation>
            WaitForPresentationAsync(
                CancellationToken cancellationToken)
        {
            lock (_stateLock)
            {
                if (_presentation != null)
                {
                    return UniTask.FromResult(_presentation);
                }

                return _presentationSource
                    .Task
                    .AttachExternalCancellation(
                        cancellationToken);
            }
        }

        private static UniTaskCompletionSource<ISplashPresentation>
            CreatePresentationSource()
        {
            return new UniTaskCompletionSource<
                ISplashPresentation>();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(SplashFlow));
            }
        }

        public void Dispose()
        {
            lock (_stateLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            _shutdownSource.Cancel();
            _shutdownSource.Dispose();
        }
    }
}
