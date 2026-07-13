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

        private ISplashPresentation _presentation;

        private UniTaskCompletionSource<ISplashPresentation>
            _presentationSource =
                CreatePresentationSource();

        private bool _disposed;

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
                presentation =>
                    presentation.PlayEnterAsync(
                        cancellationToken),
                cancellationToken);
        }

        public UniTask PlayExitAsync(
            CancellationToken cancellationToken = default)
        {
            return ExecuteAsync(
                presentation =>
                    presentation.PlayExitAsync(
                        cancellationToken),
                cancellationToken);
        }

        private async UniTask ExecuteAsync(
            Func<ISplashPresentation, UniTask> action,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            await _gate
                .WaitAsync(cancellationToken)
                .AsUniTask();

            try
            {
                ISplashPresentation presentation =
                    await WaitForPresentationAsync(
                        cancellationToken);

                await action(presentation);
            }
            finally
            {
                _gate.Release();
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
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _gate.Dispose();
        }
    }
}