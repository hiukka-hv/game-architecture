using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;
using UnityEngine.Purchasing;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Threading;
using static UnityArchitect.Core.Async.SafeEventInvoker;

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
                new Dictionary<string, IAPProductDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<string, (PendingOrder Native, IAPStoreOrder Snapshot)> _pendingUnityOrders =
            new Dictionary<string, (PendingOrder Native, IAPStoreOrder Snapshot)>(StringComparer.Ordinal);
        private readonly Dictionary<string, TaskCompletionSource<bool>>
            _confirmationWaiters =
                new Dictionary<string, TaskCompletionSource<bool>>(StringComparer.Ordinal);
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

        public UnityIAPStore(IMainThreadDispatcher dispatcher, TimeSpan initializationTimeout, TimeSpan callbackTimeout)
        {
            _dispatcher = dispatcher
                ?? throw new ArgumentNullException(nameof(dispatcher));
            _initializationTimeout = RequireTimeout(initializationTimeout, nameof(initializationTimeout));
            _callbackTimeout = RequireTimeout(callbackTimeout, nameof(callbackTimeout));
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

                    await EnsureConnectedAsync(operationToken).ConfigureAwait(false);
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

        private async Task EnsureConnectedAsync(CancellationToken operationToken)
        {
            ConnectionState connection = await _dispatcher.InvokeAsync(
                    () => _controller.GetConnectionState(),
                    operationToken)
                .ConfigureAwait(false);

            if (connection == ConnectionState.Connected)
            {
                return;
            }

            Task connect = await _dispatcher.InvokeAsync(() => _controller.Connect(), operationToken)
                .ConfigureAwait(false);

            await WaitForCallerAsync(connect, operationToken).ConfigureAwait(false);

            connection = await _dispatcher.InvokeAsync(() => _controller.GetConnectionState(), operationToken)
                .ConfigureAwait(false);

            if (connection != ConnectionState.Connected)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(LastError)
                        ? "Unity IAP store failed to connect."
                        : LastError);
            }
        }

        public async Task PurchaseAsync(string productId, CancellationToken cancellationToken = default)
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

            await _dispatcher.InvokeAsync(() => PublishEditorPurchase(normalized, decision), cancellationToken)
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

        public async Task<IAPRestoreResult> RestoreAsync(CancellationToken cancellationToken = default)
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
                return new IAPRestoreResult(false, "Unity IAP store is not connected.");
            }

            TaskCompletionSource<IAPRestoreResult> completion =
                new TaskCompletionSource<IAPRestoreResult>(TaskCreationOptions.RunContinuationsAsynchronously);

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

            return await WaitForCallbackAsync(completion.Task, cancellationToken, "restore transactions")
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

                    if (string.Equals(product.Id, productId, StringComparison.Ordinal))
                    {
                        return product;
                    }
                }
            }

            throw new InvalidOperationException(
                $"Unity IAP product snapshot '{productId}' is unavailable.");
        }

        private void PublishEditorPurchase(string productId, IAPEditorPurchaseSimulation.Decision decision)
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
    }
}
