using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.IAP.Tests
{
    [Timeout(5000)]
    public sealed class IAPServiceTests
    {
        private const string ProductId = "coins_small";

        [Test]
        public async Task Initialize_UsesStorePurchaseCapability()
        {
            FakeStore store = CreateStore(canPurchase: true);
            using (IAPService service = CreateService(store))
            {
                await service.InitializeAsync();

                Assert.That(
                    service.Current.State,
                    Is.EqualTo(IAPServiceState.Ready));
                Assert.That(service.Current.CanPurchase, Is.True);

                store.Disconnect("offline");

                Assert.That(
                    service.Current.State,
                    Is.EqualTo(IAPServiceState.Degraded));
                Assert.That(service.Current.CanPurchase, Is.False);
                Assert.That(service.Current.LastError, Is.EqualTo("offline"));
            }
        }

        [Test]
        public async Task StoreProblem_WhenStoreStillAcceptsPurchases_KeepsPurchasing()
        {
            FakeStore store = CreateStore(canPurchase: true);
            using (IAPService service = CreateService(store))
            {
                await service.InitializeAsync();

                store.ReportProblem("unidentified order");

                Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Degraded));
                Assert.That(service.Current.CanPurchase, Is.True);
            }
        }

        [Test]
        public async Task Changed_WhenRaisedOffMainThread_IsPostedWithCurrentState()
        {
            FakeStore store = CreateStore(canPurchase: true);
            var dispatcher = new QueueDispatcher();
            using (var service = new IAPService(
                store,
                new RecordingProcessor(),
                new[] { new IAPProductDefinition(ProductId, IAPProductType.Consumable) },
                null,
                dispatcher))
            {
                IAPServiceSnapshot observed = null;
                service.Changed += snapshot => observed = snapshot;

                await service.InitializeAsync();
                Assert.That(observed, Is.Null);

                dispatcher.Drain();
                Assert.That(observed.State, Is.EqualTo(IAPServiceState.Ready));
            }
        }

        [Test]
        public async Task Initialize_DegradedFetchCanRemainPurchasable()
        {
            FakeStore store = CreateStore(canPurchase: true);
            store.IsDegradedValue = true;
            store.LastErrorValue = "purchase history unavailable";

            using (IAPService service = CreateService(store))
            {
                await service.InitializeAsync();

                Assert.That(
                    service.Current.State,
                    Is.EqualTo(IAPServiceState.Degraded));
                Assert.That(service.Current.CanPurchase, Is.True);
            }
        }

        [Test]
        public async Task Purchase_FulfillsBeforeConfirming()
        {
            FakeStore store = CreateStore(canPurchase: true);
            RecordingProcessor processor = new RecordingProcessor();
            using (IAPService service = CreateService(store, processor))
            {
                await service.InitializeAsync();
                Task<IAPPurchaseResult> purchase =
                    service.PurchaseAsync(ProductId);

                store.PublishPending(CreateOrder());
                IAPPurchaseResult result = await purchase;

                Assert.That(result.Succeeded, Is.True);
                Assert.That(processor.ProcessedOrderIds, Is.EqualTo(
                    new[] { "order-1" }));
                Assert.That(store.ConfirmedTokens, Is.EqualTo(
                    new[] { "order-1" }));
                Assert.That(service.Current.PendingOrderCount, Is.Zero);
            }
        }

        [Test]
        public async Task DeferredOrder_RemainsPendingAndCanRetry()
        {
            FakeStore store = CreateStore(canPurchase: true);
            RecordingProcessor processor = new RecordingProcessor
            {
                Result = IAPPurchaseProcessingResult.Deferred("retry")
            };
            using (IAPService service = CreateService(store, processor))
            {
                await service.InitializeAsync();
                store.PublishPending(CreateOrder());

                Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
                Assert.That(processor.ProcessedOrderIds, Has.Count.EqualTo(1));
                Assert.That(store.ConfirmedTokens, Is.Empty);

                processor.Result = IAPPurchaseProcessingResult.Fulfilled();
                await service.RetryPendingAsync();

                Assert.That(service.Current.PendingOrderCount, Is.Zero);
                Assert.That(store.ConfirmedTokens, Is.EqualTo(
                    new[] { "order-1" }));
            }
        }

        [Test]
        public async Task CallerCancellation_DoesNotCancelAcceptedOrder()
        {
            FakeStore store = CreateStore(canPurchase: true);
            RecordingProcessor processor = new RecordingProcessor();
            using (IAPService service = CreateService(store, processor))
            {
                await service.InitializeAsync();
                using (CancellationTokenSource cancellation =
                       new CancellationTokenSource())
                {
                    Task<IAPPurchaseResult> purchase =
                        service.PurchaseAsync(
                            ProductId,
                            cancellation.Token);
                    cancellation.Cancel();

                    bool cancellationObserved = false;
                    try
                    {
                        await purchase;
                    }
                    catch (OperationCanceledException)
                    {
                        cancellationObserved = true;
                    }
                    Assert.That(cancellationObserved, Is.True);
                }

                store.PublishPending(CreateOrder());

                Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
                Assert.That(processor.ProcessedOrderIds, Has.Count.EqualTo(1));
            }
        }

        [Test]
        public async Task Order_WhenProcessorThrows_LogsWarningAndStaysPending()
        {
            FakeStore store = CreateStore(canPurchase: true);
            var log = new RecordingLog();
            using (IAPService service = CreateService(store, new ThrowingProcessor(), log))
            {
                await service.InitializeAsync();

                store.PublishPending(CreateOrder());
                await WaitUntilAsync(() => log.Count(LogLevel.Warning) == 1);

                Assert.That(log.Messages[0], Does.Contain("stays pending"));
                Assert.That(log.Exceptions[0], Is.InstanceOf<InvalidOperationException>());
                Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
                Assert.That(store.ConfirmedTokens, Is.Empty);
            }
        }

        [Test]
        public async Task Order_WhenProcessorRejects_LogsWarning()
        {
            FakeStore store = CreateStore(canPurchase: true);
            var log = new RecordingLog();
            var processor = new RecordingProcessor { Result = IAPPurchaseProcessingResult.Rejected("not entitled") };
            using (IAPService service = CreateService(store, processor, log))
            {
                await service.InitializeAsync();

                store.PublishPending(CreateOrder());
                await WaitUntilAsync(() => log.Count(LogLevel.Warning) == 1);

                Assert.That(log.Messages[0], Does.Contain("not entitled"));
            }
        }

        [Test]
        public async Task Order_WhenNoLogService_StillHandlesProcessorFailure()
        {
            FakeStore store = CreateStore(canPurchase: true);
            using (IAPService service = CreateService(store, new ThrowingProcessor()))
            {
                await service.InitializeAsync();

                store.PublishPending(CreateOrder());

                Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task Restore_DelegatesToStore()
        {
            FakeStore store = CreateStore(canPurchase: true);
            using (IAPService service = CreateService(store))
            {
                await service.InitializeAsync();
                IAPRestoreResult result = await service.RestoreAsync();

                Assert.That(result.RequestSucceeded, Is.True);
                Assert.That(store.RestoreCalls, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task VerifierReject_DoesNotRunFulfillment()
        {
            RecordingVerifier verifier = new RecordingVerifier
            {
                Result = IAPPurchaseVerificationResult.Rejected("invalid")
            };
            RecordingProcessor fulfillment = new RecordingProcessor();
            IAPVerifyingPurchaseProcessor processor =
                new IAPVerifyingPurchaseProcessor(
                    verifier,
                    fulfillment);

            IAPPurchaseProcessingResult result =
                await processor.ProcessAsync(CreateOrder());

            Assert.That(
                result.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Rejected));
            Assert.That(fulfillment.ProcessedOrderIds, Is.Empty);
        }

        private static IAPService CreateService(
            FakeStore store,
            IIAPPurchaseProcessor processor = null,
            ILogService log = null)
        {
            return new IAPService(
                store,
                processor ?? new RecordingProcessor(),
                new[]
                {
                    new IAPProductDefinition(
                        ProductId,
                        IAPProductType.Consumable)
                },
                null,
                null,
                log);
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            for (int attempt = 0; attempt < 200 && !condition(); attempt++)
            {
                await Task.Delay(10);
            }

            Assert.That(condition(), Is.True, "Condition was not reached.");
        }

        private static FakeStore CreateStore(bool canPurchase)
        {
            return new FakeStore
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
                "FakeStore",
                "receipt",
                string.Empty,
                false,
                true);
        }

        private sealed class FakeStore : IIAPStore
        {
            public IReadOnlyList<IAPProductSnapshot> Products => ProductsValue;
            public bool CanPurchase => CanPurchaseValue;
            public bool IsDegraded => IsDegradedValue;
            public string LastError => LastErrorValue;

            public IReadOnlyList<IAPProductSnapshot> ProductsValue =
                Array.Empty<IAPProductSnapshot>();
            public bool CanPurchaseValue;
            public bool IsDegradedValue;
            public string LastErrorValue = string.Empty;
            public int RestoreCalls;
            public readonly List<string> ConfirmedTokens =
                new List<string>();

            public event Action<IReadOnlyList<IAPProductSnapshot>>
                ProductsChanged;
            public event Action<IAPStoreOrder> OrderDiscovered;
            public event Action<IAPStorePurchaseFailure> PurchaseFailed
            {
                add { }
                remove { }
            }
            public event Action<string> Disconnected;

            public Task InitializeAsync(
                IReadOnlyList<IAPProductDefinition> products,
                CancellationToken cancellationToken = default)
            {
                ProductsChanged?.Invoke(ProductsValue);
                return Task.CompletedTask;
            }

            public Task PurchaseAsync(
                string productId,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task<IAPRestoreResult> RestoreAsync(
                CancellationToken cancellationToken = default)
            {
                RestoreCalls++;
                return Task.FromResult(new IAPRestoreResult(true));
            }

            public Task ConfirmAsync(
                string orderToken,
                CancellationToken cancellationToken = default)
            {
                ConfirmedTokens.Add(orderToken);
                return Task.CompletedTask;
            }

            public void PublishPending(IAPPurchaseOrder order)
            {
                OrderDiscovered?.Invoke(
                    new IAPStoreOrder(order.OrderId, order));
            }

            public void ReportProblem(string message)
            {
                Disconnected?.Invoke(message);
            }

            public void Disconnect(string message)
            {
                CanPurchaseValue = false;
                Disconnected?.Invoke(message);
            }

            public void Dispose()
            {
            }
        }

        private sealed class RecordingProcessor : IIAPPurchaseProcessor
        {
            public IAPPurchaseProcessingResult Result =
                IAPPurchaseProcessingResult.Fulfilled();
            public readonly List<string> ProcessedOrderIds =
                new List<string>();

            public Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                ProcessedOrderIds.Add(order.OrderId);
                return Task.FromResult(Result);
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

        private sealed class RecordingLog : ILogService
        {
            private readonly object _gate = new object();
            private readonly List<LogLevel> _levels = new List<LogLevel>();
            public readonly List<string> Messages = new List<string>();
            public readonly List<Exception> Exceptions = new List<Exception>();

            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message) => Log(level, message, null);

            public void Log(LogLevel level, string message, Exception exception)
            {
                lock (_gate)
                {
                    _levels.Add(level);
                    Messages.Add(message);
                    Exceptions.Add(exception);
                }
            }

            public int Count(LogLevel level)
            {
                lock (_gate)
                {
                    return _levels.FindAll(candidate => candidate == level).Count;
                }
            }
        }

        private sealed class QueueDispatcher : IMainThreadDispatcher
        {
            private readonly Queue<Action> _queue = new Queue<Action>();
            public bool IsMainThread => false;

            public bool TryPost(Action action)
            {
                lock (_queue)
                {
                    _queue.Enqueue(action);
                }

                return true;
            }

            public void Drain()
            {
                lock (_queue)
                {
                    while (_queue.Count > 0)
                    {
                        _queue.Dequeue()();
                    }
                }
            }

            public void Post(Action action) => TryPost(action);

            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<TResult> InvokeAsync<TResult>(
                Func<TResult> function,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }
        }

        private sealed class RecordingVerifier : IIAPPurchaseVerifier
        {
            public IAPPurchaseVerificationResult Result =
                IAPPurchaseVerificationResult.Verified();

            public Task<IAPPurchaseVerificationResult> VerifyAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(Result);
            }
        }
    }
}
