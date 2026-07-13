using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game.Loading
{
    internal sealed class LoadingFlow :
        ILoadingFlow,
        ILoadingFlowHost,
        IDisposable
    {
        private readonly LoadingConfig _config;
        private readonly object _stateLock;
        private readonly SemaphoreSlim _operationGate;

        private ILoadingPresentation _presentation;

        private UniTaskCompletionSource<ILoadingPresentation>
            _presentationSource;

        private bool _disposed;
        private bool _shown;

        public LoadingFlow(
            LoadingConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));

            _config.Validate();

            _stateLock = new object();

            _operationGate =
                new SemaphoreSlim(1, 1);

            _presentationSource =
                CreatePresentationSource();
        }

        public void Attach(
            ILoadingPresentation presentation)
        {
            ThrowIfDisposed();

            if (presentation == null)
            {
                throw new ArgumentNullException(
                    nameof(presentation));
            }

            lock (_stateLock)
            {
                if (_presentation != null &&
                    !ReferenceEquals(
                        _presentation,
                        presentation))
                {
                    throw new InvalidOperationException(
                        "A loading presentation is already attached.");
                }

                _presentation = presentation;

                _presentationSource.TrySetResult(
                    presentation);
            }
        }

        public void Detach(
            ILoadingPresentation presentation)
        {
            if (_disposed ||
                presentation == null)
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
                _shown = false;

                _presentationSource =
                    CreatePresentationSource();
            }
        }

        public async UniTask WaitUntilReadyAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            await WaitForPresentationAsync(
                cancellationToken);
        }

        public async UniTask ShowAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            ILoadingPresentation presentation =
                await WaitForPresentationAsync(
                    cancellationToken);

            if (_shown)
            {
                return;
            }

            await presentation.ShowAsync(
                cancellationToken);

            _shown = true;
        }

        public async UniTask RunAsync(
            Func<CancellationToken, UniTask> operation,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (operation == null)
            {
                throw new ArgumentNullException(
                    nameof(operation));
            }

            if (!_shown)
            {
                throw new InvalidOperationException(
                    "Loading presentation must be shown before running a loading operation.");
            }

            await _operationGate.WaitAsync(
                cancellationToken);

            try
            {
                UniTask operationTask =
                    operation(cancellationToken);

                UniTask minimumDurationTask =
                    WaitMinimumDurationAsync(
                        cancellationToken);

                await UniTask.WhenAll(
                    operationTask,
                    minimumDurationTask);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private UniTask WaitMinimumDurationAsync(
            CancellationToken cancellationToken)
        {
            float duration =
                _config.MinimumDisplayDuration;

            if (duration <= 0f)
            {
                return UniTask.CompletedTask;
            }

            return UniTask.Delay(
                TimeSpan.FromSeconds(duration),
                DelayType.UnscaledDeltaTime,
                PlayerLoopTiming.Update,
                cancellationToken);
        }

        private UniTask<ILoadingPresentation>
            WaitForPresentationAsync(
                CancellationToken cancellationToken)
        {
            lock (_stateLock)
            {
                if (_presentation != null)
                {
                    return UniTask.FromResult(
                        _presentation);
                }

                return _presentationSource
                    .Task
                    .AttachExternalCancellation(
                        cancellationToken);
            }
        }

        private static UniTaskCompletionSource<ILoadingPresentation>
            CreatePresentationSource()
        {
            return new UniTaskCompletionSource<
                ILoadingPresentation>();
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
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _operationGate.Dispose();
        }
    }
}