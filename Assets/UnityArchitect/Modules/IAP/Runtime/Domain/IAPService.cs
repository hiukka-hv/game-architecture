using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Async;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;
using static UnityArchitect.Core.Async.TaskCancellation;

[assembly: InternalsVisibleTo("UnityArchitect.IAP.Tests")]

namespace UnityArchitect.Systems.IAP
{
    internal sealed partial class IAPService :
        IIAPService,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly IIAPStore _store;
        private readonly IIAPPurchaseProcessor _processor;
        private readonly IReadOnlyList<IAPProductDefinition> _definitions;
        private readonly TimeSpan? _purchaseWaitTimeout;
        private readonly IMainThreadDispatcher _dispatcher;
        private readonly ILogService _log;
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();
        private readonly Dictionary<
            string,
            TaskCompletionSource<IAPPurchaseResult>> _purchaseRequests =
                new Dictionary<
                    string,
                    TaskCompletionSource<IAPPurchaseResult>>(
                        StringComparer.Ordinal);
        private readonly Dictionary<string, IAPStoreOrder> _pendingOrders =
            new Dictionary<string, IAPStoreOrder>(StringComparer.Ordinal);
        private readonly Dictionary<string, Task> _processingOrders =
            new Dictionary<string, Task>(StringComparer.Ordinal);
        private readonly HashSet<string> _knownOrderTokens = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, IAPPurchaseOrder> _terminalOrders = new Dictionary<string, IAPPurchaseOrder>(
            StringComparer.Ordinal);
        private readonly HashSet<string> _awaitingConfirmation = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, TaskCompletionSource<IAPPurchaseResult>> _orderRequestOwners =
            new Dictionary<string, TaskCompletionSource<IAPPurchaseResult>>(StringComparer.Ordinal);

        private IReadOnlyList<IAPProductSnapshot> _products =
            Array.Empty<IAPProductSnapshot>();
        private IAPServiceState _state = IAPServiceState.Uninitialized;
        private bool _canPurchase;
        private string _lastError = string.Empty;
        private TaskCompletionSource<bool> _initializationOwner;
        private bool _disposed;
        private int _activeOperations;
        private bool _lifetimeCancellationFinished;
        private readonly TaskCompletionSource<bool> _lifetimeReleased =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task LifetimeReleased => _lifetimeReleased.Task;

        public event Action<IAPServiceSnapshot> Changed;
        public event Action<IAPPurchaseResult> PurchaseCompleted;

        public IAPServiceSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return CreateSnapshotLocked();
                }
            }
        }

        public IAPService(IIAPStore store, IIAPPurchaseProcessor processor, IReadOnlyList<IAPProductDefinition> definitions)
            : this(store, processor, definitions, null)
        {
        }

        public IAPService(
            IIAPStore store,
            IIAPPurchaseProcessor processor,
            IReadOnlyList<IAPProductDefinition> definitions,
            TimeSpan? purchaseWaitTimeout,
            IMainThreadDispatcher dispatcher = null,
            ILogService log = null)
        {
            _dispatcher = dispatcher;
            _log = log;
            ValidatePurchaseWaitTimeout(purchaseWaitTimeout);
            _purchaseWaitTimeout = purchaseWaitTimeout;
            _store = store
                ?? throw new ArgumentNullException(nameof(store));
            _processor = processor
                ?? throw new ArgumentNullException(nameof(processor));
            _definitions = CopyDefinitions(definitions);

            _store.ProductsChanged += HandleProductsChanged;
            _store.OrderDiscovered += HandleOrderDiscovered;
            _store.PurchaseFailed += HandlePurchaseFailed;
            _store.Disconnected += HandleDisconnected;
        }

        internal static void ValidatePurchaseWaitTimeout(TimeSpan? timeout)
        {
            if (timeout.HasValue && (timeout.Value.TotalSeconds < 1d || timeout.Value.TotalSeconds > 300d))
            {
                throw new ArgumentOutOfRangeException(nameof(timeout), "IAP purchase wait timeout must be between 1 and 300 seconds.");
            }
        }

        public void Dispose()
        {
            KeyValuePair<
                string,
                TaskCompletionSource<IAPPurchaseResult>>[] requests;
            IAPServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _state = IAPServiceState.Disposed;
                _initializationOwner?.TrySetCanceled();
                _initializationOwner = null;
                _canPurchase = false;
                _lastError = string.Empty;
                requests = new KeyValuePair<
                    string,
                    TaskCompletionSource<IAPPurchaseResult>>[
                    _purchaseRequests.Count];
                int requestIndex = 0;

                foreach (KeyValuePair<
                             string,
                             TaskCompletionSource<IAPPurchaseResult>> request in
                         _purchaseRequests)
                {
                    requests[requestIndex++] = request;
                }
                _purchaseRequests.Clear();
                _pendingOrders.Clear();
                _knownOrderTokens.Clear();
                _terminalOrders.Clear();
                _awaitingConfirmation.Clear();
                _orderRequestOwners.Clear();
                snapshot = CreateSnapshotLocked();
            }

            var failures = new List<Exception>();
            TryCleanup(() => _store.ProductsChanged -= HandleProductsChanged, failures);
            TryCleanup(() => _store.OrderDiscovered -= HandleOrderDiscovered, failures);
            TryCleanup(() => _store.PurchaseFailed -= HandlePurchaseFailed, failures);
            TryCleanup(() => _store.Disconnected -= HandleDisconnected, failures);
            TryCleanup(_lifetime.Cancel, failures);

            for (int index = 0; index < requests.Length; index++)
            {
                requests[index].Value.TrySetResult(
                    new IAPPurchaseResult(
                        IAPPurchaseStatus.Unavailable,
                        requests[index].Key,
                        message: "IAP service was disposed."));
            }

            FinishLifetimeCancellation(failures);
            NotifyChanged(snapshot);

            if (failures.Count > 0)
            {
                throw new AggregateException("IAP service cleanup failed.", failures);
            }
        }

        private CancellationToken BeginOperationLocked()
        {
            CancellationToken token = _lifetime.Token;
            _activeOperations++;
            return token;
        }

        private void EndOperation()
        {
            bool release;
            lock (_sync)
            {
                _activeOperations--;
                release = _activeOperations == 0 && _lifetimeCancellationFinished;
            }

            if (release)
            {
                ReleaseLifetime();
            }
        }

        private void FinishLifetimeCancellation(List<Exception> failures)
        {
            bool release;
            lock (_sync)
            {
                _lifetimeCancellationFinished = true;
                release = _activeOperations == 0;
            }

            if (release)
            {
                Exception failure = ReleaseLifetime();
                if (failure != null)
                {
                    failures.Add(failure);
                }
            }
        }

        private Exception ReleaseLifetime()
        {
            try
            {
                _lifetime.Dispose();
                _lifetimeReleased.TrySetResult(true);
                return null;
            }
            catch (Exception exception)
            {
                _lifetimeReleased.TrySetException(exception);
                _ = ObserveFailureAsync(_lifetimeReleased.Task);
                return exception;
            }
        }

        private static void TryCleanup(Action cleanup, List<Exception> failures)
        {
            try
            {
                cleanup();
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }

        private void HandleProductsChanged(IReadOnlyList<IAPProductSnapshot> products)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
            }

            IReadOnlyList<IAPProductSnapshot> productSnapshot = CopyProducts(products);
            bool canPurchase = _store.CanPurchase;
            IAPServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _products = productSnapshot;
                _canPurchase = canPurchase;
                snapshot = CreateSnapshotLocked();
            }

            NotifyChanged(snapshot);
        }

        // The store also reports unidentified or conflicting orders here, so only the store decides whether
        // purchases are still possible.
        private void HandleDisconnected(string message)
        {
            bool canPurchase = _store.CanPurchase;
            IAPServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                if (_state == IAPServiceState.Ready)
                {
                    _state = IAPServiceState.Degraded;
                }

                _canPurchase = canPurchase;
                _lastError = string.IsNullOrWhiteSpace(message)
                    ? "IAP store disconnected."
                    : message;
                snapshot = CreateSnapshotLocked();
            }

            NotifyChanged(snapshot);
        }

        private IAPServiceSnapshot CreateSnapshotLocked()
        {
            return new IAPServiceSnapshot(
                _state,
                _products,
                _canPurchase,
                _pendingOrders.Count,
                _lastError,
                _purchaseRequests.Keys);
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(IAPService));
            }
        }

        private void NotifyChanged(IAPServiceSnapshot snapshot)
        {
            bool isDisposed = snapshot.State == IAPServiceState.Disposed;
            // A queued notification carries the state at delivery, never an older one.
            RaiseOnMainThread(
                () => InvokeSafely(Changed, snapshot, isDisposed),
                () => InvokeSafely(Changed, isDisposed ? snapshot : Current, isDisposed));
        }

        private void NotifyPurchaseStateChanged()
        {
            IAPServiceSnapshot snapshot;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                snapshot = CreateSnapshotLocked();
            }

            NotifyChanged(snapshot);
        }

        private void NotifyPurchaseCompleted(IAPPurchaseResult result)
        {
            Action raise = () => InvokeSafely(PurchaseCompleted, result);
            RaiseOnMainThread(raise, raise);
        }

        private void RaiseOnMainThread(Action raiseNow, Action raiseQueued)
        {
            if (_dispatcher == null || _dispatcher.IsMainThread || !_dispatcher.TryPost(raiseQueued))
            {
                raiseNow();
            }
        }

        private void InvokeSafely<T>(Action<T> handlers, T value, bool allowDisposed = false)
        {
            SafeEventInvoker.InvokeSafely(handlers, value, allowDisposed ? (Func<bool>)null : IsDisposed);
        }

        private static IReadOnlyList<IAPProductDefinition> CopyDefinitions(
            IReadOnlyList<IAPProductDefinition> definitions)
        {
            if (definitions == null || definitions.Count == 0)
            {
                throw new ArgumentException(
                    "IAP requires at least one product definition.",
                    nameof(definitions));
            }

            IAPProductDefinition[] copy =
                new IAPProductDefinition[definitions.Count];
            HashSet<string> ids =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < definitions.Count; index++)
            {
                IAPProductDefinition definition = definitions[index]
                    ?? throw new ArgumentException(
                        $"IAP product definition at index {index} is null.",
                        nameof(definitions));

                if (!ids.Add(definition.Id))
                {
                    throw new ArgumentException(
                        $"Duplicate IAP product id '{definition.Id}'.",
                        nameof(definitions));
                }

                copy[index] = definition;
            }

            return Array.AsReadOnly(copy);
        }

        private static IReadOnlyList<IAPProductSnapshot> CopyProducts(
            IReadOnlyList<IAPProductSnapshot> products)
        {
            if (products == null || products.Count == 0)
            {
                return Array.Empty<IAPProductSnapshot>();
            }

            IAPProductSnapshot[] copy =
                new IAPProductSnapshot[products.Count];

            for (int index = 0; index < products.Count; index++)
            {
                copy[index] = products[index]
                    ?? throw new ArgumentException(
                        $"IAP product snapshot at index {index} is null.",
                        nameof(products));
            }

            return Array.AsReadOnly(copy);
        }
    }
}
