using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    [Timeout(5000)]
    public sealed class IAPServiceContractTests
    {
        private const string ProductId = "coins_small";

        [Test]
        public async Task InitializeAsync_WhenConcurrent_CoalescesStoreRequest()
        {
            var initialization = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.InitializeHandler = _ => initialization.Task;
            using IAPService service = CreateService(store);

            Task first = service.InitializeAsync();
            Task second = service.InitializeAsync();

            Assert.That(
                store.InitializeCount,
                Is.EqualTo(1),
                "Concurrent callers must share one store initialization.");
            Assert.That(
                service.Current.State,
                Is.EqualTo(IAPServiceState.Initializing));

            initialization.SetResult(true);
            await Task.WhenAll(first, second);

            Assert.That(
                service.Current.State,
                Is.EqualTo(IAPServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_AfterFailure_AllowsRetry()
        {
            ControlledStore store = CreateStore(true);
            store.InitializeHandler = _ => store.InitializeCount == 1
                ? Task.FromException(
                    new InvalidOperationException("store unavailable"))
                : Task.CompletedTask;
            using IAPService service = CreateService(store);

            InvalidOperationException error = null;

            try
            {
                await service.InitializeAsync();
            }
            catch (InvalidOperationException exception)
            {
                error = exception;
            }

            Assert.That(error, Is.Not.Null);
            Assert.That(
                service.Current.State,
                Is.EqualTo(IAPServiceState.Failed));

            await service.InitializeAsync();

            Assert.That(store.InitializeCount, Is.EqualTo(2));
            Assert.That(
                service.Current.State,
                Is.EqualTo(IAPServiceState.Ready));
        }

        [Test]
        public async Task InitializeAsync_WhenCallerCancels_StoreKeepsOwnership()
        {
            var initialization = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var ready = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.InitializeHandler = _ => initialization.Task;
            using IAPService service = CreateService(store);
            service.Changed += snapshot =>
            {
                if (snapshot.State == IAPServiceState.Ready)
                {
                    ready.TrySetResult(true);
                }
            };
            using var cancellation = new CancellationTokenSource();

            Task waiting = service.InitializeAsync(cancellation.Token);
            cancellation.Cancel();

            OperationCanceledException error = null;

            try
            {
                await waiting;
            }
            catch (OperationCanceledException exception)
            {
                error = exception;
            }

            Assert.That(error, Is.Not.Null);
            Assert.That(store.InitializationToken.IsCancellationRequested,
                Is.False);

            initialization.SetResult(true);
            await ready.Task;

            Assert.That(
                service.Current.State,
                Is.EqualTo(IAPServiceState.Ready));
        }

        [Test]
        public async Task PurchaseAsync_WhenUnavailable_ReturnsAndPublishesFailure()
        {
            ControlledStore store = CreateStore(false);
            using IAPService service = CreateService(store);
            IAPPurchaseResult published = null;
            service.PurchaseCompleted += result => published = result;

            IAPPurchaseResult result =
                await service.PurchaseAsync(ProductId);

            Assert.That(
                result.Status,
                Is.EqualTo(IAPPurchaseStatus.Unavailable));
            Assert.That(published, Is.SameAs(result));
            Assert.That(store.PurchaseCount, Is.Zero);
        }

        [Test]
        public async Task PurchaseAsync_WhenProductAlreadyActive_RejectsDuplicate()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();

            Task<IAPPurchaseResult> first =
                service.PurchaseAsync(ProductId);
            IAPPurchaseResult duplicate =
                await service.PurchaseAsync(ProductId);

            Assert.That(
                duplicate.Status,
                Is.EqualTo(IAPPurchaseStatus.Failed));
            Assert.That(store.PurchaseCount, Is.EqualTo(1));

            store.PublishOrder("token-1", CreateOrder());
            IAPPurchaseResult completed = await first;

            Assert.That(completed.Succeeded, Is.True);
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "token-1" }));
        }

        [Test]
        public async Task OrderDiscovered_WhenTokenRepeats_CoalescesProcessing()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            IAPPurchaseOrder order = CreateOrder();

            store.PublishOrder("token-1", order);
            store.PublishOrder("token-1", order);

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));

            processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            await store.Confirmation.Task;

            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task PurchaseAsync_WhenProcessorThrows_RemainsPending()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(
                store,
                new ThrowingProcessor());
            await service.InitializeAsync();

            Task<IAPPurchaseResult> purchase =
                service.PurchaseAsync(ProductId);
            store.PublishOrder("token-failed-verification", CreateOrder());
            IAPPurchaseResult result = await purchase;

            Assert.That(
                result.Status,
                Is.EqualTo(IAPPurchaseStatus.Deferred));
            Assert.That(
                result.Message,
                Does.Contain("backend unavailable"));
            Assert.That(store.ConfirmedTokens, Is.Empty);
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Events_WhenObserverThrows_ContinueInvokingObservers()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            int changedCount = 0;
            int purchaseCount = 0;
            service.Changed += _ =>
                throw new InvalidOperationException("observer");
            service.Changed += _ => changedCount++;
            service.PurchaseCompleted += _ =>
                throw new InvalidOperationException("observer");
            service.PurchaseCompleted += _ => purchaseCount++;

            await service.InitializeAsync();
            store.CanPurchaseValue = false;
            store.PublishProducts();
            await service.PurchaseAsync(ProductId);

            Assert.That(changedCount, Is.GreaterThanOrEqualTo(2));
            Assert.That(purchaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Dispose_WhenPurchaseActive_CompletesWaitingCaller()
        {
            ControlledStore store = CreateStore(true);
            IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase =
                service.PurchaseAsync(ProductId);

            service.Dispose();
            IAPPurchaseResult result = await purchase;

            Assert.That(
                result.Status,
                Is.EqualTo(IAPPurchaseStatus.Unavailable));
            Assert.That(
                service.Current.State,
                Is.EqualTo(IAPServiceState.Disposed));
        }

        [Test]
        public async Task RestoreAsync_BeforeInitialization_DoesNotCallStore()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);

            IAPRestoreResult result = await service.RestoreAsync();

            Assert.That(result.RequestSucceeded, Is.False);
            Assert.That(store.RestoreCount, Is.Zero);
        }

        private static IAPService CreateService(
            ControlledStore store,
            IIAPPurchaseProcessor processor = null)
        {
            return new IAPService(
                store,
                processor ?? new ImmediateProcessor(),
                new[]
                {
                    new IAPProductDefinition(
                        ProductId,
                        IAPProductType.Consumable)
                });
        }

        private static ControlledStore CreateStore(bool canPurchase)
        {
            return new ControlledStore
            {
                CanPurchaseValue = canPurchase,
                ProductsValue = new[]
                {
                    new IAPProductSnapshot(
                        ProductId,
                        IAPProductType.Consumable,
                        IAPProductAvailability.Available,
                        "Coins",
                        string.Empty,
                        "$0.99",
                        0.99m,
                        "USD")
                }
            };
        }

        private static IAPPurchaseOrder CreateOrder()
        {
            return new IAPPurchaseOrder(
                "order-1",
                "transaction-1",
                new[] { ProductId },
                "test",
                "receipt",
                string.Empty,
                false,
                true);
        }

        private sealed class ControlledStore : IIAPStore
        {
            public IReadOnlyList<IAPProductSnapshot> Products => ProductsValue;
            public bool CanPurchase => CanPurchaseValue;
            public bool IsDegraded => false;
            public string LastError => string.Empty;

            public IReadOnlyList<IAPProductSnapshot> ProductsValue =
                Array.Empty<IAPProductSnapshot>();
            public bool CanPurchaseValue;
            public Func<CancellationToken, Task> InitializeHandler;
            public int InitializeCount;
            public int PurchaseCount;
            public int RestoreCount;
            public CancellationToken InitializationToken;
            public readonly List<string> ConfirmedTokens =
                new List<string>();
            public readonly TaskCompletionSource<bool> Confirmation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public event Action<IReadOnlyList<IAPProductSnapshot>>
                ProductsChanged;
            public event Action<IAPStoreOrder> OrderDiscovered;
            public event Action<IAPStorePurchaseFailure> PurchaseFailed
            {
                add { }
                remove { }
            }
            public event Action<string> Disconnected
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                IReadOnlyList<IAPProductDefinition> products,
                CancellationToken cancellationToken = default)
            {
                InitializeCount++;
                InitializationToken = cancellationToken;
                Task task = InitializeHandler?.Invoke(cancellationToken)
                    ?? Task.CompletedTask;
                return task;
            }

            public Task PurchaseAsync(
                string productId,
                CancellationToken cancellationToken = default)
            {
                PurchaseCount++;
                return Task.CompletedTask;
            }

            public Task<IAPRestoreResult> RestoreAsync(
                CancellationToken cancellationToken = default)
            {
                RestoreCount++;
                return Task.FromResult(new IAPRestoreResult(true));
            }

            public Task ConfirmAsync(
                string orderToken,
                CancellationToken cancellationToken = default)
            {
                ConfirmedTokens.Add(orderToken);
                Confirmation.TrySetResult(true);
                return Task.CompletedTask;
            }

            public void PublishOrder(
                string token,
                IAPPurchaseOrder order)
            {
                OrderDiscovered?.Invoke(new IAPStoreOrder(token, order));
            }

            public void PublishProducts()
            {
                ProductsChanged?.Invoke(ProductsValue);
            }

            public void Dispose()
            {
            }
        }

        private sealed class ImmediateProcessor : IIAPPurchaseProcessor
        {
            public Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(
                    IAPPurchaseProcessingResult.Fulfilled());
            }
        }

        private sealed class BlockingProcessor : IIAPPurchaseProcessor
        {
            private readonly TaskCompletionSource<
                IAPPurchaseProcessingResult> _completion =
                    new TaskCompletionSource<IAPPurchaseProcessingResult>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

            public int ProcessCount { get; private set; }

            public Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                ProcessCount++;
                return _completion.Task;
            }

            public void Complete(IAPPurchaseProcessingResult result)
            {
                _completion.TrySetResult(result);
            }
        }

        private sealed class ThrowingProcessor : IIAPPurchaseProcessor
        {
            public Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                throw new InvalidOperationException("backend unavailable");
            }
        }
    }
}
