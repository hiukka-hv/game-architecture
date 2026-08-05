using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal sealed partial class UnityIAPStore : IIAPStore
    {
        private readonly object _sync = new object();
        private readonly SemaphoreSlim _initializationGate =
            new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, IAPProductDefinition>
            _definitionsById =
                new Dictionary<string, IAPProductDefinition>(
                    StringComparer.Ordinal);
        private readonly Dictionary<string, PendingOrder>
            _pendingUnityOrders =
                new Dictionary<string, PendingOrder>(StringComparer.Ordinal);
        private readonly Dictionary<string, TaskCompletionSource<bool>>
            _confirmationWaiters =
                new Dictionary<string, TaskCompletionSource<bool>>(
                    StringComparer.Ordinal);

        private StoreController _controller;
        private IReadOnlyList<IAPProductSnapshot> _products =
            Array.Empty<IAPProductSnapshot>();
        private IReadOnlyList<IAPProductDefinition> _definitionOrder =
            Array.Empty<IAPProductDefinition>();
        private TaskCompletionSource<bool> _productFetch;
        private TaskCompletionSource<bool> _purchaseFetch;
        private bool _handlersAttached;
        private bool _degraded;
        private string _lastError = string.Empty;
        private bool _disposed;

        public event Action<IReadOnlyList<IAPProductSnapshot>>
            ProductsChanged;
        public event Action<IAPStoreOrder> OrderDiscovered;
        public event Action<IAPStorePurchaseFailure> PurchaseFailed;
        public event Action<string> Disconnected;

        public IReadOnlyList<IAPProductSnapshot> Products
        {
            get
            {
                lock (_sync)
                {
                    return _products;
                }
            }
        }

        public bool IsDegraded
        {
            get
            {
                lock (_sync)
                {
                    return _degraded;
                }
            }
        }

        public string LastError
        {
            get
            {
                lock (_sync)
                {
                    return _lastError;
                }
            }
        }

        public async Task InitializeAsync(
            IReadOnlyList<IAPProductDefinition> products,
            CancellationToken cancellationToken = default)
        {
            RequireProducts(products);
            ThrowIfDisposed();

            await _initializationGate
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            try
            {
                await UniTask.SwitchToMainThread(cancellationToken);
                ThrowIfDisposed();

                EnsureController();
                SetDefinitions(products);
                SetFallbackProducts(products);

                lock (_sync)
                {
                    _degraded = false;
                    _lastError = string.Empty;
                }

                if (_controller.GetConnectionState() !=
                    ConnectionState.Connected)
                {
                    await WaitForCallerAsync(
                            _controller.Connect(),
                            cancellationToken)
                        .ConfigureAwait(false);

                    await UniTask.SwitchToMainThread(cancellationToken);

                    if (_controller.GetConnectionState() !=
                        ConnectionState.Connected)
                    {
                        throw new InvalidOperationException(
                            string.IsNullOrWhiteSpace(LastError)
                                ? "Unity IAP store failed to connect."
                                : LastError);
                    }
                }

                TaskCompletionSource<bool> productFetch =
                    new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

                lock (_sync)
                {
                    _productFetch = productFetch;
                }

                _controller.FetchProductsWithNoRetries(
                    CreateStoreDefinitions(products));

                await WaitForCallerAsync(
                        productFetch.Task,
                        cancellationToken)
                    .ConfigureAwait(false);
                await UniTask.SwitchToMainThread(cancellationToken);

                TaskCompletionSource<bool> purchaseFetch =
                    new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

                lock (_sync)
                {
                    _purchaseFetch = purchaseFetch;
                }

                _controller.ProcessPendingOrdersOnPurchasesFetched(false);
                _controller.FetchPurchases();

                await WaitForCallerAsync(
                        purchaseFetch.Task,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            finally
            {
                lock (_sync)
                {
                    _productFetch = null;
                    _purchaseFetch = null;
                }

                _initializationGate.Release();
            }
        }

        public async Task PurchaseAsync(
            string productId,
            CancellationToken cancellationToken = default)
        {
            string normalized = IAPProductId.Require(productId);
            await UniTask.SwitchToMainThread(cancellationToken);
            ThrowIfDisposed();

            Product product =
                _controller?.GetProductByCatalogListingId(normalized);

            if (product == null || !product.availableToPurchase)
            {
                throw new InvalidOperationException(
                    $"Unity IAP product '{normalized}' is unavailable.");
            }

            _controller.PurchaseProduct(product);
        }

        public async Task<IAPRestoreResult> RestoreAsync(
            CancellationToken cancellationToken = default)
        {
            await UniTask.SwitchToMainThread(cancellationToken);
            ThrowIfDisposed();

            if (_controller == null ||
                _controller.GetConnectionState() != ConnectionState.Connected)
            {
                return new IAPRestoreResult(
                    false,
                    "Unity IAP store is not connected.");
            }

            TaskCompletionSource<IAPRestoreResult> completion =
                new TaskCompletionSource<IAPRestoreResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            _controller.RestoreTransactions(
                (success, message) =>
                    completion.TrySetResult(
                        new IAPRestoreResult(success, message)));

            return await WaitForCallerAsync(
                    completion.Task,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public async Task ConfirmAsync(
            string orderToken,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(orderToken))
            {
                throw new ArgumentException(
                    "Unity IAP order token cannot be empty.",
                    nameof(orderToken));
            }

            await UniTask.SwitchToMainThread(cancellationToken);
            ThrowIfDisposed();

            PendingOrder pending;
            TaskCompletionSource<bool> completion;

            lock (_sync)
            {
                if (!_pendingUnityOrders.TryGetValue(
                        orderToken,
                        out pending))
                {
                    throw new InvalidOperationException(
                        $"Unity IAP pending order '{orderToken}' is no longer available.");
                }

                if (_confirmationWaiters.ContainsKey(orderToken))
                {
                    throw new InvalidOperationException(
                        $"Unity IAP order '{orderToken}' is already being confirmed.");
                }

                completion = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _confirmationWaiters.Add(orderToken, completion);
            }

            try
            {
                _controller.ConfirmPurchase(pending);
            }
            catch
            {
                lock (_sync)
                {
                    _confirmationWaiters.Remove(orderToken);
                }

                throw;
            }

            await WaitForCallerAsync(
                    completion.Task,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public void Dispose()
        {
            TaskCompletionSource<bool>[] confirmations;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                confirmations = new TaskCompletionSource<bool>[
                    _confirmationWaiters.Count];
                _confirmationWaiters.Values.CopyTo(confirmations, 0);
                _confirmationWaiters.Clear();
                _pendingUnityOrders.Clear();
                _productFetch?.TrySetCanceled();
                _purchaseFetch?.TrySetCanceled();
            }

            DetachHandlers();

            for (int index = 0; index < confirmations.Length; index++)
            {
                confirmations[index].TrySetCanceled();
            }

            // An initialization waiter can still be unwinding after service
            // disposal. The semaphore owns no unmanaged resource until its
            // WaitHandle is requested, which this adapter never does.
        }

        private void EnsureController()
        {
            if (_controller == null)
            {
                _controller = UnityIAPServices.StoreController();
            }

            if (_handlersAttached)
            {
                return;
            }

            _controller.OnStoreDisconnected += HandleStoreDisconnected;
            _controller.OnProductsFetched += HandleProductsFetched;
            _controller.OnProductsFetchFailed += HandleProductsFetchFailed;
            _controller.OnPurchasesFetched += HandlePurchasesFetched;
            _controller.OnPurchasesFetchFailed +=
                HandlePurchasesFetchFailed;
            _controller.OnPurchasePending += HandlePurchasePending;
            _controller.OnPurchaseConfirmed += HandlePurchaseConfirmed;
            _controller.OnPurchaseFailed += HandleUnityPurchaseFailed;
            _controller.OnPurchaseDeferred += HandlePurchaseDeferred;
            _handlersAttached = true;
        }

        private void DetachHandlers()
        {
            if (!_handlersAttached || _controller == null)
            {
                return;
            }

            _controller.OnStoreDisconnected -= HandleStoreDisconnected;
            _controller.OnProductsFetched -= HandleProductsFetched;
            _controller.OnProductsFetchFailed -= HandleProductsFetchFailed;
            _controller.OnPurchasesFetched -= HandlePurchasesFetched;
            _controller.OnPurchasesFetchFailed -=
                HandlePurchasesFetchFailed;
            _controller.OnPurchasePending -= HandlePurchasePending;
            _controller.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
            _controller.OnPurchaseFailed -= HandleUnityPurchaseFailed;
            _controller.OnPurchaseDeferred -= HandlePurchaseDeferred;
            _handlersAttached = false;
        }

        private void MarkDegraded(string message)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _degraded = true;
                _lastError = message ?? string.Empty;
            }

            InvokeSafely(Disconnected, message ?? string.Empty);
        }

        private void HandleCallbackFailure(
            string context,
            Exception exception)
        {
            string detail = exception?.Message;
            MarkDegraded(
                string.IsNullOrWhiteSpace(detail)
                    ? context
                    : context + ": " + detail);
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(UnityIAPStore));
                }
            }
        }

        private static void RequireProducts(
            IReadOnlyList<IAPProductDefinition> products)
        {
            if (products == null || products.Count == 0)
            {
                throw new ArgumentException(
                    "Unity IAP requires at least one product.",
                    nameof(products));
            }
        }

        private static void InvokeSafely<T>(Action<T> handlers, T value)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<T>)invocationList[index]).Invoke(value);
                }
                catch
                {
                    // Store callbacks must remain isolated from observers.
                }
            }
        }

        private static async Task WaitForCallerAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task.ConfigureAwait(false);
                return;
            }

            TaskCompletionSource<bool> cancellation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (task != await Task.WhenAny(
                        task,
                        cancellation.Task).ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task.ConfigureAwait(false);
        }

        private static async Task<T> WaitForCallerAsync<T>(
            Task<T> task,
            CancellationToken cancellationToken)
        {
            await WaitForCallerAsync((Task)task, cancellationToken)
                .ConfigureAwait(false);
            return await task.ConfigureAwait(false);
        }
    }
}
