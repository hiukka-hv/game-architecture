using System;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Privacy
{
    internal sealed partial class PrivacyConsentService
    {
        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            Task operation;
            TaskCompletionSource<bool> owner = null;
            PrivacyConsentServiceSnapshot snapshot = null;

            lock (_sync)
            {
                if (_current.State == PrivacyConsentServiceState.Ready ||
                    _current.State == PrivacyConsentServiceState.Degraded)
                {
                    return;
                }

                if (_initializationTask == null)
                {
                    owner = CreateCompletionSource();
                    _initializationTask = owner.Task;
                    snapshot = SetStateLocked(
                        PrivacyConsentServiceState.Initializing,
                        string.Empty);
                }

                operation = _initializationTask;
            }

            if (owner != null)
            {
                NotifyChanged(snapshot);
                _ = RunInitializationAsync(owner);
                _ = ObserveFailureAsync(operation);
            }

            await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await InitializeAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            Task operation;
            TaskCompletionSource<bool> owner = null;

            lock (_sync)
            {
                if (_refreshTask == null)
                {
                    owner = CreateCompletionSource();
                    _refreshTask = owner.Task;
                }

                operation = _refreshTask;
            }

            if (owner != null)
            {
                _ = RunRefreshAsync(owner);
                _ = ObserveFailureAsync(operation);
            }

            await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        public Task RequestConsentAsync(
            CancellationToken cancellationToken = default)
        {
            return RunInteractiveAsync(
                PrivacyInteractiveOperation.RequestConsent,
                cancellationToken);
        }

        public Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            return RunInteractiveAsync(
                PrivacyInteractiveOperation.ShowPrivacyOptions,
                cancellationToken);
        }

        private async Task RunInteractiveAsync(
            PrivacyInteractiveOperation operationKind,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            await InitializeAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            Task operation;
            TaskCompletionSource<bool> owner = null;

            lock (_sync)
            {
                if (_interactiveTask == null)
                {
                    owner = CreateCompletionSource();
                    _interactiveTask = owner.Task;
                    _interactiveOperation = operationKind;
                }
                else if (_interactiveOperation != operationKind)
                {
                    throw new InvalidOperationException(
                        $"Privacy consent interaction '{operationKind}' " +
                        $"cannot start while '{_interactiveOperation}' is " +
                        "in progress.");
                }

                operation = _interactiveTask;
            }

            if (owner != null)
            {
                _ = RunInteractiveOwnerAsync(
                    owner,
                    operationKind,
                    cancellationToken);
                _ = ObserveFailureAsync(operation);
            }

            await WaitForCallerAsync(operation, cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task RunInitializationAsync(
            TaskCompletionSource<bool> owner)
        {
            try
            {
                await ExecuteProviderAsync(
                        token => _provider.InitializeAsync(
                            _purposes,
                            token),
                        _lifetime.Token)
                    .ConfigureAwait(false);

                PrivacyConsentServiceSnapshot snapshot =
                    ApplyProviderSnapshot(RequireProviderSnapshot());

                lock (_sync)
                {
                    _initializationTask = null;
                }

                owner.TrySetResult(true);
                NotifyChanged(snapshot);
            }
            catch (OperationCanceledException)
            {
                CompleteInitializationFailure(
                    owner,
                    "Privacy consent initialization was cancelled.",
                    cancelled: true);
            }
            catch (Exception exception)
            {
                CompleteInitializationFailure(
                    owner,
                    exception.Message,
                    cancelled: false,
                    exception);
            }
        }

        private async Task RunRefreshAsync(
            TaskCompletionSource<bool> owner)
        {
            try
            {
                await ExecuteProviderAsync(
                        _provider.RefreshAsync,
                        _lifetime.Token)
                    .ConfigureAwait(false);

                PrivacyConsentServiceSnapshot snapshot =
                    ApplyProviderSnapshot(RequireProviderSnapshot());

                lock (_sync)
                {
                    _refreshTask = null;
                }

                owner.TrySetResult(true);
                NotifyChanged(snapshot);
            }
            catch (OperationCanceledException)
            {
                CompleteRefreshFailure(
                    owner,
                    "Privacy consent refresh was cancelled.",
                    cancelled: true);
            }
            catch (Exception exception)
            {
                CompleteRefreshFailure(
                    owner,
                    exception.Message,
                    cancelled: false,
                    exception);
            }
        }

        private async Task RunInteractiveOwnerAsync(
            TaskCompletionSource<bool> owner,
            PrivacyInteractiveOperation operationKind,
            CancellationToken startCancellationToken)
        {
            try
            {
                startCancellationToken.ThrowIfCancellationRequested();
                Func<CancellationToken, Task> operation =
                    operationKind ==
                        PrivacyInteractiveOperation.RequestConsent
                        ? _provider.RequestConsentAsync
                        : _provider.ShowPrivacyOptionsAsync;

                await ExecuteProviderAsync(
                        operation,
                        startCancellationToken,
                        _lifetime.Token)
                    .ConfigureAwait(false);

                PrivacyConsentServiceSnapshot snapshot =
                    ApplyProviderSnapshot(RequireProviderSnapshot());

                lock (_sync)
                {
                    _interactiveTask = null;
                    _interactiveOperation = null;
                }

                owner.TrySetResult(true);
                NotifyChanged(snapshot);
            }
            catch (OperationCanceledException)
            {
                CompleteInteractiveCancellation(owner);
            }
            catch (Exception exception)
            {
                CompleteInteractiveFailure(
                    owner,
                    exception.Message,
                    cancelled: false,
                    exception);
            }
        }

        private void CompleteInitializationFailure(
            TaskCompletionSource<bool> owner,
            string message,
            bool cancelled,
            Exception exception = null)
        {
            PrivacyConsentServiceSnapshot snapshot;

            lock (_sync)
            {
                _initializationTask = null;
                snapshot = _disposed
                    ? _current
                    : SetFailureLocked(message);
            }

            CompleteOwner(owner, cancelled, exception);
            NotifyChanged(snapshot);
        }

        private void CompleteRefreshFailure(
            TaskCompletionSource<bool> owner,
            string message,
            bool cancelled,
            Exception exception = null)
        {
            PrivacyConsentServiceSnapshot snapshot;

            lock (_sync)
            {
                _refreshTask = null;
                snapshot = _disposed
                    ? _current
                    : SetFailureLocked(message);
            }

            CompleteOwner(owner, cancelled, exception);
            NotifyChanged(snapshot);
        }

        private void CompleteInteractiveFailure(
            TaskCompletionSource<bool> owner,
            string message,
            bool cancelled,
            Exception exception = null)
        {
            PrivacyConsentServiceSnapshot snapshot;

            lock (_sync)
            {
                _interactiveTask = null;
                _interactiveOperation = null;
                snapshot = _disposed
                    ? _current
                    : SetFailureLocked(message);
            }

            CompleteOwner(owner, cancelled, exception);
            NotifyChanged(snapshot);
        }

        private void CompleteInteractiveCancellation(
            TaskCompletionSource<bool> owner)
        {
            lock (_sync)
            {
                _interactiveTask = null;
                _interactiveOperation = null;
            }

            owner.TrySetCanceled();
        }

        private static void CompleteOwner(
            TaskCompletionSource<bool> owner,
            bool cancelled,
            Exception exception)
        {
            if (cancelled)
            {
                owner.TrySetCanceled();
            }
            else
            {
                owner.TrySetException(exception);
            }
        }

        private async Task ExecuteProviderAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken)
        {
            await ExecuteProviderAsync(
                    operation,
                    cancellationToken,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task ExecuteProviderAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken gateCancellationToken,
            CancellationToken operationCancellationToken)
        {
            bool entered = false;

            try
            {
                await _providerGate.WaitAsync(gateCancellationToken)
                    .ConfigureAwait(false);
                entered = true;
                gateCancellationToken.ThrowIfCancellationRequested();
                await operation(operationCancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                if (entered)
                {
                    _providerGate.Release();
                }
            }
        }

        private enum PrivacyInteractiveOperation
        {
            RequestConsent = 0,
            ShowPrivacyOptions = 1
        }
    }
}
