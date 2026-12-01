using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal sealed partial class UnityIAPStore : IIAPStore
    {
        private readonly object _sync = new object();
        private readonly SemaphoreSlim _initializationGate =
            new SemaphoreSlim(1, 1);
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly TimeSpan _initializationTimeout;
        private readonly TimeSpan _callbackTimeout;
        private readonly Dictionary<string, IAPProductDefinition>
            _definitionsById =
                new Dictionary<string, IAPProductDefinition>(
                    StringComparer.Ordinal);
        private readonly Dictionary<string, (PendingOrder Native, IAPStoreOrder Snapshot)> _pendingUnityOrders =
            new Dictionary<string, (PendingOrder Native, IAPStoreOrder Snapshot)>(StringComparer.Ordinal);
        private readonly Dictionary<string, TaskCompletionSource<bool>>
            _confirmationWaiters =
                new Dictionary<string, TaskCompletionSource<bool>>(
                    StringComparer.Ordinal);
        private readonly Dictionary<string, IAPPurchaseOrder> _confirmedUnityOrders =
            new Dictionary<string, IAPPurchaseOrder>(StringComparer.Ordinal);
#if UNITY_EDITOR
        private readonly Dictionary<string, IAPPurchaseOrder> _pendingEditorOrders =
            new Dictionary<string, IAPPurchaseOrder>(StringComparer.Ordinal);
#endif

        private StoreController _controller;
        private IReadOnlyList<IAPProductSnapshot> _products =
            Array.Empty<IAPProductSnapshot>();
        private IReadOnlyList<IAPProductDefinition> _definitionOrder =
            Array.Empty<IAPProductDefinition>();
        private TaskCompletionSource<bool> _productFetch;
        private TaskCompletionSource<bool> _purchaseFetch;
        private bool _handlersAttached;
        private bool _degraded;
        private bool _canPurchase;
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

        public bool CanPurchase
        {
            get
            {
                lock (_sync)
                {
                    return _canPurchase;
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

        public UnityIAPStore(
            IMainThreadDispatcher dispatcher,
            TimeSpan initializationTimeout,
            TimeSpan callbackTimeout)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _initializationTimeout = RequireTimeout(
                initializationTimeout,
                nameof(initializationTimeout));
            _callbackTimeout = RequireTimeout(
                callbackTimeout,
                nameof(callbackTimeout));
        }

        public async Task InitializeAsync(
            IReadOnlyList<IAPProductDefinition> products,
            CancellationToken cancellationToken = default)
        {
            RequireProducts(products);
            ThrowIfDisposed();

            using (CancellationTokenSource timeout =
                   CreateTimeoutSource(
                       cancellationToken,
                       _initializationTimeout))
            {
                CancellationToken operationToken = timeout.Token;

                await _initializationGate
                    .WaitAsync(operationToken)
                    .ConfigureAwait(false);

                try
                {
                    await DrainOutstandingFetchesAsync(operationToken).ConfigureAwait(false);
                    await _dispatcher.InvokeAsync(
                            () =>
                            {
                                ThrowIfDisposed();
                                EnsureController();
                                SetDefinitions(products);
                                SetFallbackProducts(products);
                            },
                            operationToken)
                        .ConfigureAwait(false);

                    lock (_sync)
                    {
                        ThrowIfDisposed();
                        _degraded = false;
                        _canPurchase = false;
                        _lastError = string.Empty;
                    }

                    ConnectionState connection =
                        await _dispatcher.InvokeAsync(
                                () => _controller.GetConnectionState(),
                                operationToken)
                            .ConfigureAwait(false);

                    if (connection != ConnectionState.Connected)
                    {
                        Task connect = await _dispatcher.InvokeAsync(
                                () => _controller.Connect(),
                                operationToken)
                            .ConfigureAwait(false);

                        await WaitForCallerAsync(
                                connect,
                                operationToken)
                            .ConfigureAwait(false);

                        connection = await _dispatcher.InvokeAsync(
                                () => _controller.GetConnectionState(),
                                operationToken)
                            .ConfigureAwait(false);

                        if (connection != ConnectionState.Connected)
                        {
                            throw new InvalidOperationException(
                                string.IsNullOrWhiteSpace(LastError)
                                    ? "Unity IAP store failed to connect."
                                    : LastError);
                        }
                    }

                    await FetchOwnedAsync(true, products, operationToken).ConfigureAwait(false);
                    await FetchOwnedAsync(false, products, operationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (!cancellationToken.IsCancellationRequested && !IsDisposed())
                    {
                        throw new TimeoutException(
                            $"Unity IAP initialization exceeded " +
                            $"{_initializationTimeout.TotalSeconds:0.##} " +
                            "seconds.");
                    }

                    throw;
                }
                finally
                {
                    _initializationGate.Release();
                }
            }
        }

        private async Task DrainOutstandingFetchesAsync(CancellationToken cancellationToken)
        {
            Task productFetch;
            Task purchaseFetch;
            lock (_sync)
            {
                ThrowIfDisposed();
                productFetch = _productFetch?.Task ?? Task.CompletedTask;
                purchaseFetch = _purchaseFetch?.Task ?? Task.CompletedTask;
            }

            // SDK fetch callbacks have no request ID. Do not replace an unresolved owner.
            await WaitForCallerAsync(Task.WhenAll(productFetch, purchaseFetch), cancellationToken).ConfigureAwait(false);
        }

        private async Task FetchOwnedAsync(bool fetchProducts, IReadOnlyList<IAPProductDefinition> products, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_sync)
            {
                ThrowIfDisposed();
                if (fetchProducts)
                {
                    _productFetch = completion;
                }
                else
                {
                    _purchaseFetch = completion;
                }
            }

            _ = DispatchFetchAsync(fetchProducts, products, completion);
            await WaitForCallerAsync(completion.Task, cancellationToken).ConfigureAwait(false);
        }

        private async Task DispatchFetchAsync(bool fetchProducts, IReadOnlyList<IAPProductDefinition> products, TaskCompletionSource<bool> completion)
        {
            try
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    ThrowIfDisposed();
                    if (fetchProducts)
                    {
                        _controller.FetchProductsWithNoRetries(CreateStoreDefinitions(products));
                    }
                    else
                    {
                        _controller.FetchPurchases();
                    }
                }, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                CompleteFetch(fetchProducts, completion, exception);
            }
        }

        private void CompleteFetch(bool fetchProducts, TaskCompletionSource<bool> completion, Exception failure = null)
        {
            if (completion == null)
            {
                return;
            }

            lock (_sync)
            {
                if (fetchProducts && ReferenceEquals(_productFetch, completion))
                {
                    _productFetch = null;
                }
                else if (!fetchProducts && ReferenceEquals(_purchaseFetch, completion))
                {
                    _purchaseFetch = null;
                }

                if (failure == null)
                {
                    completion.TrySetResult(true);
                }
                else
                {
                    completion.TrySetException(failure);
                    _ = completion.Task.Exception;
                }
            }
        }

        public async Task PurchaseAsync(
            string productId,
            CancellationToken cancellationToken = default)
        {
            string normalized = IAPProductId.Require(productId);
#if UNITY_EDITOR
            Task<IAPEditorPurchaseSimulation.Decision> request =
                await _dispatcher.InvokeAsync(
                        () =>
                        {
                            ThrowIfDisposed();
                            Product product = _controller?
                                .GetProductByCatalogListingId(normalized);

                            if (product == null ||
                                !product.availableToPurchase)
                            {
                                throw new InvalidOperationException(
                                    $"Unity IAP product '{normalized}' is " +
                                    "unavailable.");
                            }

                            return IAPEditorPurchaseSimulation.RequestAsync(
                                GetProductSnapshot(normalized),
                                cancellationToken);
                        },
                        cancellationToken)
                    .ConfigureAwait(false);
            IAPEditorPurchaseSimulation.Decision decision = await request
                .ConfigureAwait(false);

            await _dispatcher.InvokeAsync(
                    () => PublishEditorPurchase(normalized, decision),
                    cancellationToken)
                .ConfigureAwait(false);
#else
            await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();
                        Product product = _controller?
                            .GetProductByCatalogListingId(normalized);

                        if (product == null ||
                            !product.availableToPurchase)
                        {
                            throw new InvalidOperationException(
                                $"Unity IAP product '{normalized}' is " +
                                "unavailable.");
                        }

                        _controller.PurchaseProduct(product);
                    },
                    cancellationToken)
                .ConfigureAwait(false);
#endif
        }

        public async Task<IAPRestoreResult> RestoreAsync(
            CancellationToken cancellationToken = default)
        {
            bool connected = await _dispatcher.InvokeAsync(
                    () =>
                    {
                        ThrowIfDisposed();
                        return _controller != null &&
                               _controller.GetConnectionState() ==
                               ConnectionState.Connected;
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (!connected)
            {
                return new IAPRestoreResult(
                    false,
                    "Unity IAP store is not connected.");
            }

            TaskCompletionSource<IAPRestoreResult> completion =
                new TaskCompletionSource<IAPRestoreResult>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            await _dispatcher.InvokeAsync(
                    () =>
                        _controller.RestoreTransactions(
                            (success, message) =>
                                completion.TrySetResult(
                                    new IAPRestoreResult(
                                        success,
                                        message))),
                    cancellationToken)
                .ConfigureAwait(false);

            return await WaitForCallbackAsync(
                    completion.Task,
                    cancellationToken,
                    "restore transactions")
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

            cancellationToken.ThrowIfCancellationRequested();
            PendingOrder pending;
            TaskCompletionSource<bool> completion;
            bool startConfirmation = false;

            lock (_sync)
            {
                ThrowIfDisposed();

                if (_confirmedUnityOrders.ContainsKey(orderToken) && !_pendingUnityOrders.ContainsKey(orderToken))
                {
                    return;
                }

#if UNITY_EDITOR
                if (_pendingEditorOrders.TryGetValue(orderToken, out IAPPurchaseOrder editorOrder))
                {
                    _pendingEditorOrders.Remove(orderToken);
                    _confirmedUnityOrders[orderToken] = IAPOrderIdentity.Capture(editorOrder);
                    return;
                }
#endif

                if (!_pendingUnityOrders.TryGetValue(orderToken, out var accepted))
                {
                    throw new InvalidOperationException($"Unity IAP pending order '{orderToken}' is no longer available.");
                }

                pending = accepted.Native;
                if (!_confirmationWaiters.TryGetValue(
                        orderToken,
                        out completion))
                {
                    completion = new TaskCompletionSource<bool>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    _confirmationWaiters.Add(orderToken, completion);
                    startConfirmation = true;
                }
            }

            if (startConfirmation)
            {
                _ = DispatchConfirmationAsync(orderToken, pending, completion);
            }

            await WaitForCallbackAsync(completion.Task, cancellationToken, $"confirm order '{orderToken}'").ConfigureAwait(false);
        }

        private async Task DispatchConfirmationAsync(string orderToken, PendingOrder pending, TaskCompletionSource<bool> completion)
        {
            try
            {
                await _dispatcher.InvokeAsync(() =>
                {
                    ThrowIfDisposed();
                    _controller.ConfirmPurchase(pending);
                }, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                lock (_sync)
                {
                    if (_confirmationWaiters.TryGetValue(orderToken, out TaskCompletionSource<bool> active) &&
                        ReferenceEquals(active, completion))
                    {
                        _confirmationWaiters.Remove(orderToken);
                        completion.TrySetException(exception);
                        _ = completion.Task.Exception;
                    }
                }
            }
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
#if UNITY_EDITOR
                _pendingEditorOrders.Clear();
#endif
                _confirmedUnityOrders.Clear();
                _canPurchase = false;
                _productFetch?.TrySetCanceled();
                _purchaseFetch?.TrySetCanceled();
                _productFetch = null;
                _purchaseFetch = null;
            }

            for (int index = 0; index < confirmations.Length; index++)
            {
                confirmations[index].TrySetCanceled();
            }

            if (_dispatcher.IsMainThread)
            {
                DetachHandlers();
            }
            else if (!_dispatcher.TryPost(DetachHandlers))
            {
                // Preserve callback detachment when the dispatcher no longer accepts work.
                DetachHandlers();
            }

            // An initialization waiter can still be unwinding after service
            // disposal. The semaphore owns no unmanaged resource until its
            // WaitHandle is requested, which this adapter never does.
        }

        private void EnsureController()
        {
            if (_controller == null)
            {
#if UNITY_EDITOR
                // The fake controller supplies Editor product metadata and
                // purchase history. Purchase confirmation is owned by the
                // Unity Architect Editor simulator instead of package UI.
                _controller = UnityIAPServices.StoreController("fake");
#else
                _controller = UnityIAPServices.StoreController();
#endif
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

#if UNITY_EDITOR
        private IAPProductSnapshot GetProductSnapshot(string productId)
        {
            lock (_sync)
            {
                for (int index = 0; index < _products.Count; index++)
                {
                    IAPProductSnapshot product = _products[index];

                    if (string.Equals(
                            product.Id,
                            productId,
                            StringComparison.Ordinal))
                    {
                        return product;
                    }
                }
            }

            throw new InvalidOperationException(
                $"Unity IAP product snapshot '{productId}' is unavailable.");
        }

        private void PublishEditorPurchase(
            string productId,
            IAPEditorPurchaseSimulation.Decision decision)
        {
            ThrowIfDisposed();

            if (decision ==
                IAPEditorPurchaseSimulation.Decision.Cancelled)
            {
                InvokeSafely(
                    PurchaseFailed,
                    new IAPStorePurchaseFailure(
                        productId,
                        IAPPurchaseStatus.Cancelled,
                        "Editor purchase was cancelled."));
                return;
            }

            IAPStoreOrder order =
                IAPEditorPurchaseSimulation.CreateOrder(productId);

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _pendingEditorOrders.Add(order.Token, order.Order);
            }

            InvokeSafely(OrderDiscovered, order);
        }
#endif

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

        private async Task<T> WaitForCallbackAsync<T>(
            Task<T> task,
            CancellationToken cancellationToken,
            string operation)
        {
            using (CancellationTokenSource timeout =
                   CreateTimeoutSource(
                       cancellationToken,
                       _callbackTimeout))
            {
                try
                {
                    return await WaitForCallerAsync(
                            task,
                            timeout.Token)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    if (!cancellationToken.IsCancellationRequested && !task.IsCanceled)
                    {
                        throw new TimeoutException(
                            $"Unity IAP {operation} exceeded " +
                            $"{_callbackTimeout.TotalSeconds:0.##} seconds.");
                    }

                    throw;
                }
            }
        }

        private async Task WaitForCallbackAsync(
            Task task,
            CancellationToken cancellationToken,
            string operation)
        {
            await WaitForCallbackAsync(
                    WrapTask(task),
                    cancellationToken,
                    operation)
                .ConfigureAwait(false);
        }

        private static async Task<bool> WrapTask(Task task)
        {
            await task.ConfigureAwait(false);
            return true;
        }

        private static CancellationTokenSource CreateTimeoutSource(
            CancellationToken cancellationToken,
            TimeSpan timeout)
        {
            CancellationTokenSource source =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);
            source.CancelAfter(timeout);
            return source;
        }

        private static TimeSpan RequireTimeout(
            TimeSpan value,
            string parameterName)
        {
            if (value < TimeSpan.FromSeconds(1d) ||
                value > TimeSpan.FromMinutes(5d))
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    "Unity IAP timeouts must be between 1 and 300 seconds.");
            }

            return value;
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

        private bool IsDisposed()
        {
            lock (_sync)
            {
                return _disposed;
            }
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
