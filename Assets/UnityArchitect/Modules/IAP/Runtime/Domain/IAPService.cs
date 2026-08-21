using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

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

        private IReadOnlyList<IAPProductSnapshot> _products =
            Array.Empty<IAPProductSnapshot>();
        private IAPServiceState _state = IAPServiceState.Uninitialized;
        private bool _canPurchase;
        private string _lastError = string.Empty;
        private Task _initializationTask;
        private bool _disposed;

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

        public IAPService(
            IIAPStore store,
            IIAPPurchaseProcessor processor,
            IReadOnlyList<IAPProductDefinition> definitions)
        {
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
                snapshot = CreateSnapshotLocked();
            }

            _store.ProductsChanged -= HandleProductsChanged;
            _store.OrderDiscovered -= HandleOrderDiscovered;
            _store.PurchaseFailed -= HandlePurchaseFailed;
            _store.Disconnected -= HandleDisconnected;

            _lifetime.Cancel();

            for (int index = 0; index < requests.Length; index++)
            {
                requests[index].Value.TrySetResult(
                    new IAPPurchaseResult(
                        IAPPurchaseStatus.Unavailable,
                        requests[index].Key,
                        message: "IAP service was disposed."));
            }

            _lifetime.Dispose();
            NotifyChanged(snapshot);
        }

        private void HandleProductsChanged(
            IReadOnlyList<IAPProductSnapshot> products)
        {
            IAPServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _products = CopyProducts(products);
                _canPurchase = _store.CanPurchase;
                snapshot = CreateSnapshotLocked();
            }

            NotifyChanged(snapshot);
        }

        private void HandleDisconnected(string message)
        {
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

                _canPurchase = false;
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
                _lastError);
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(nameof(IAPService));
                }
            }
        }

        private void NotifyChanged(IAPServiceSnapshot snapshot)
        {
            if (snapshot.State != IAPServiceState.Disposed)
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }
                }
            }

            InvokeSafely(Changed, snapshot);
        }

        private void NotifyPurchaseCompleted(IAPPurchaseResult result)
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
            }

            InvokeSafely(PurchaseCompleted, result);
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
                    // Observers must not corrupt store ownership or fulfillment.
                }
            }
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
