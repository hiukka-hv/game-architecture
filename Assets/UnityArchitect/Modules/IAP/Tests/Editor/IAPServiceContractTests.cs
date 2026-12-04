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
        public void InitializeAsync_WhenInitializingObserverDisposes_DoesNotStartStore()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            service.Changed += snapshot =>
            {
                if (snapshot.State == IAPServiceState.Initializing)
                {
                    service.Dispose();
                }
            };

            Assert.CatchAsync<OperationCanceledException>(async () => await service.InitializeAsync().ConfigureAwait(false));
            Assert.That(store.InitializeCount, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
        }

        [Test]
        public void Dispose_WhenInitializationIsPending_CancelsWaitingCaller()
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.InitializeHandler = _ => gate.Task;
            using IAPService service = CreateService(store);
            Task waiting = service.InitializeAsync();

            try
            {
                service.Dispose();

                Assert.CatchAsync<OperationCanceledException>(async () => await waiting.ConfigureAwait(false));
                Assert.That(waiting.IsCanceled, Is.True);
                Assert.That(gate.Task.IsCompleted, Is.False);
                Assert.That(store.InitializationToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                gate.TrySetResult(true);
            }
        }

        [Test]
        public void Dispose_WhenConcurrentCallersWaitForInitialization_CancelsAllCallers()
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.InitializeHandler = _ => gate.Task;
            using IAPService service = CreateService(store);
            Task first = service.InitializeAsync();
            Task second = service.InitializeAsync();

            try
            {
                service.Dispose();

                Assert.CatchAsync<OperationCanceledException>(async () => await Task.WhenAll(first, second).ConfigureAwait(false));
                Assert.That(first.IsCanceled, Is.True);
                Assert.That(second.IsCanceled, Is.True);
                Assert.That(store.InitializeCount, Is.EqualTo(1));
                Assert.That(gate.Task.IsCompleted, Is.False);
            }
            finally
            {
                gate.TrySetResult(true);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InitializeAsync_WhenStoreCompletesAfterDisposal_PreservesDisposedState(bool fault)
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            var states = new List<IAPServiceState>();
            service.Changed += snapshot => states.Add(snapshot.State);
            store.InitializeHandler = _ =>
            {
                service.Dispose();
                return fault
                    ? Task.FromException(new InvalidOperationException("late store failure"))
                    : Task.CompletedTask;
            };

            Assert.CatchAsync<OperationCanceledException>(async () => await service.InitializeAsync().ConfigureAwait(false));

            Assert.That(store.InitializeCount, Is.EqualTo(1));
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
            Assert.That(service.Current.CanPurchase, Is.False);
            Assert.That(states, Is.EqualTo(new[] { IAPServiceState.Initializing, IAPServiceState.Disposed }));
        }

        [Test]
        public void InitializeAsync_AfterDisposal_RejectsNewOperation()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            service.Dispose();

            Assert.ThrowsAsync<ObjectDisposedException>(async () => await service.InitializeAsync().ConfigureAwait(false));
            Assert.That(store.InitializeCount, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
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

            Task processing = service.RetryPendingAsync();
            processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            await processing;

            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task RetryPendingAsync_WhenSnapshotOrderAlreadyFulfilled_SkipsStaleToken()
        {
            ControlledStore store = CreateStore(true);
            var gate = new TaskCompletionSource<IAPPurchaseProcessingResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            IAPPurchaseOrder first = CreateOrder("first");
            IAPPurchaseOrder second = CreateOrder("second");
            store.PublishOrder("first", first);
            store.PublishOrder("second", second);

            string retryOrderId = null;
            processor.Handler = (order, token) =>
            {
                if (retryOrderId == null)
                {
                    retryOrderId = order.OrderId;
                    return gate.Task;
                }

                return Task.FromResult(IAPPurchaseProcessingResult.Fulfilled());
            };
            Task retry = service.RetryPendingAsync();
            try
            {
                if (retryOrderId == first.OrderId)
                {
                    store.PublishOrder("second", second);
                }
                else
                {
                    store.PublishOrder("first", first);
                }
            }
            finally
            {
                gate.TrySetResult(IAPPurchaseProcessingResult.Fulfilled());
            }

            await retry;
            Assert.That(processor.ProcessCount, Is.EqualTo(4));
            Assert.That(store.ConfirmedTokens, Is.EquivalentTo(new[] { "first", "second" }));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task OrderDiscovered_WhenChangedObserverRetries_ReservesOwnerBeforeNotification()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            Task retry = null;
            int processCountDuringNotification = -1;
            bool retryCompletedDuringNotification = true;
            service.Changed += snapshot =>
            {
                if (snapshot.PendingOrderCount == 1 && retry == null)
                {
                    retry = service.RetryPendingAsync();
                    processCountDuringNotification = processor.ProcessCount;
                    retryCompletedDuringNotification = retry.IsCompleted;
                }
            };

            store.PublishOrder("token", CreateOrder());

            Assert.That(retry, Is.Not.Null);
            await retry;
            Assert.That(processCountDuringNotification, Is.Zero);
            Assert.That(retryCompletedDuringNotification, Is.False);
            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task RetryPendingAsync_WhenConcurrent_CoalescesRetryOwnedProcessing()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder());
            var gate = new TaskCompletionSource<IAPPurchaseProcessingResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            processor.Handler = (order, token) => gate.Task;

            Task first = service.RetryPendingAsync();
            Task second = service.RetryPendingAsync();
            try
            {
                Assert.That(processor.ProcessCount, Is.EqualTo(2));
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
            }
            finally
            {
                gate.TrySetResult(IAPPurchaseProcessingResult.Fulfilled());
            }

            await Task.WhenAll(first, second);
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task RetryPendingAsync_WhenCallerCancels_StopsOnlyItsWait(bool cancelInitiator)
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder());
            var gate = new TaskCompletionSource<IAPPurchaseProcessingResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            processor.Handler = (order, token) => gate.Task;
            using var cancellation = new CancellationTokenSource();

            Task first = service.RetryPendingAsync(cancelInitiator ? cancellation.Token : CancellationToken.None);
            Task second = service.RetryPendingAsync(cancelInitiator ? CancellationToken.None : cancellation.Token);
            Task cancelled = cancelInitiator ? first : second;
            Task remaining = cancelInitiator ? second : first;
            try
            {
                cancellation.Cancel();
                Task settled = await Task.WhenAny(cancelled, Task.Delay(TimeSpan.FromSeconds(5)));
                Assert.That(settled, Is.SameAs(cancelled));
                Assert.CatchAsync<OperationCanceledException>(async () => await cancelled.ConfigureAwait(false));
                Assert.That(processor.ProcessingToken.IsCancellationRequested, Is.False);
                Assert.That(remaining.IsCompleted, Is.False);
                Assert.That(processor.ProcessCount, Is.EqualTo(2));
            }
            finally
            {
                gate.TrySetResult(IAPPurchaseProcessingResult.Fulfilled());
            }

            await remaining;
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task RetryPendingAsync_WhenCancelled_DoesNotAdmitNextOrder()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("first", CreateOrder("first"));
            store.PublishOrder("second", CreateOrder("second"));
            var gate = new TaskCompletionSource<IAPPurchaseProcessingResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            processor.Handler = (order, token) => gate.Task;
            using var cancellation = new CancellationTokenSource();

            Task retry = service.RetryPendingAsync(cancellation.Token);
            try
            {
                cancellation.Cancel();
                Task settled = await Task.WhenAny(retry, Task.Delay(TimeSpan.FromSeconds(5)));
                Assert.That(settled, Is.SameAs(retry));
                Assert.CatchAsync<OperationCanceledException>(async () => await retry.ConfigureAwait(false));
                Assert.That(processor.ProcessCount, Is.EqualTo(3));
                Assert.That(processor.ProcessingToken.IsCancellationRequested, Is.False);
            }
            finally
            {
                gate.TrySetResult(IAPPurchaseProcessingResult.Fulfilled());
            }

            service.Dispose();
            await service.LifetimeReleased;
            Assert.That(processor.ProcessCount, Is.EqualTo(3));
        }

        [Test]
        public async Task OrderProcessing_WhenCompletionObserverRetries_JoinsUntilNotificationEnds()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            Task retry = null;
            bool observerEntered = false;
            bool completedDuringNotification = true;
            service.PurchaseCompleted += result =>
            {
                if (!observerEntered)
                {
                    observerEntered = true;
                    retry = service.RetryPendingAsync();
                    completedDuringNotification = retry.IsCompleted;
                }
            };

            store.PublishOrder("token", CreateOrder());

            Assert.That(retry, Is.Not.Null);
            await retry;
            Assert.That(completedDuringNotification, Is.False);
            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
            processor.Handler = (order, token) => Task.FromResult(IAPPurchaseProcessingResult.Fulfilled());
            await service.RetryPendingAsync();
            Assert.That(processor.ProcessCount, Is.EqualTo(2));
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task RetryPendingAsync_WaitsForWorkerNotificationsBeforeCompleting()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder());
            Task retry = service.RetryPendingAsync();
            bool completedDuringNotification = true;
            bool notificationPublished = false;
            service.Changed += snapshot =>
            {
                if (snapshot.PendingOrderCount == 0)
                {
                    completedDuringNotification = retry.IsCompleted;
                    notificationPublished = true;
                }
            };

            processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            await retry;

            Assert.That(notificationPublished, Is.True);
            Assert.That(completedDuringNotification, Is.False);
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task Dispose_WhenRetryOwnsProcessing_CancelsWorkerAndTracksUntilSettlement()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder());
            var gate = new TaskCompletionSource<IAPPurchaseProcessingResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            processor.Handler = (order, token) => gate.Task;
            Task retry = service.RetryPendingAsync();

            try
            {
                service.Dispose();
                Assert.That(processor.ProcessingToken.IsCancellationRequested, Is.True);
                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
                Assert.That(retry.IsCompleted, Is.False);
            }
            finally
            {
                gate.TrySetResult(IAPPurchaseProcessingResult.Fulfilled());
            }

            await retry;
            await service.LifetimeReleased;
            Assert.That(store.ConfirmedTokens, Is.Empty);
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
        }

        [TestCase("different-transaction", ProductId, "test", "order")]
        [TestCase("transaction", "remove_ads", "test", "order")]
        [TestCase("transaction", ProductId, "different-platform", "order")]
        [TestCase("transaction", ProductId, "test", "different-order")]
        [TestCase("", ProductId, "test", "order")]
        public async Task OrderDiscovered_WhenPendingIdentityConflicts_RetainsAcceptedPayload(
            string transactionId, string productId, string platform, string orderId)
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            IAPPurchaseOrder accepted = new IAPPurchaseOrder(
                "order",
                "transaction",
                new[] { ProductId },
                "test",
                "receipt",
                "",
                false,
                true);
            IAPPurchaseOrder conflicting = new IAPPurchaseOrder(
                orderId,
                transactionId,
                new[] { productId },
                platform,
                "secret-receipt",
                "secret-jws",
                false,
                true);
            store.PublishOrder("token", accepted);

            store.PublishOrder("token", conflicting);

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
            Assert.That(service.Current.LastError, Is.EqualTo(IAPOrderIdentity.ConflictMessage));
            IAPPurchaseOrder retried = null;
            processor.Handler = (order, token) =>
            {
                retried = order;
                return Task.FromResult(IAPPurchaseProcessingResult.Fulfilled());
            };
            await service.RetryPendingAsync();
            Assert.That(retried, Is.SameAs(accepted));
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "token" }));
        }

        [Test]
        public async Task OrderDiscovered_WhenIdentityMatchesAndProofChanges_RetriesWithUpdatedProof()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            IAPPurchaseOrder accepted = new IAPPurchaseOrder(
                "order",
                "transaction",
                new[] { ProductId, "other" },
                "test",
                "",
                "",
                false,
                true);
            IAPPurchaseOrder updated = new IAPPurchaseOrder(
                "order",
                "transaction",
                new[] { "other", ProductId },
                "test",
                "receipt",
                "jws",
                false,
                true);
            store.PublishOrder("token", accepted);
            IAPPurchaseOrder processed = null;
            processor.Handler = (order, token) =>
            {
                processed = order;
                return Task.FromResult(IAPPurchaseProcessingResult.Fulfilled());
            };

            store.PublishOrder("token", updated);

            Assert.That(processed, Is.SameAs(updated));
            Assert.That(processor.ProcessCount, Is.EqualTo(2));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
            Assert.That(service.Current.LastError, Is.Empty);
        }

        [Test]
        public async Task OrderDiscovered_WhenIdentityConflictsDuringProcessing_DoesNotReplaceOwnerOrCompleteRequest()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("token", CreateOrder("accepted"));
            Task processing = service.RetryPendingAsync();
            try
            {
                store.PublishOrder("token", CreateOrder("conflicting"));
                Assert.That(processor.ProcessCount, Is.EqualTo(1));
                Assert.That(purchase.IsCompleted, Is.False);
                Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
                Assert.That(service.Current.LastError, Is.EqualTo(IAPOrderIdentity.ConflictMessage));
            }
            finally
            {
                processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            }

            await processing;
            Assert.That((await purchase).OrderId, Is.EqualTo("accepted"));
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "token" }));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task OrderDiscovered_WhenConflictArrivesDuringSettlement_DoesNotCreateOrphanPendingOrder()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            service.PurchaseCompleted += result => store.PublishOrder("token", CreateOrder("conflicting"));

            store.PublishOrder("token", CreateOrder("accepted"));

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
            Assert.That(service.Current.LastError, Is.EqualTo(IAPOrderIdentity.ConflictMessage));
            await service.RetryPendingAsync();
            Assert.That(processor.ProcessCount, Is.EqualTo(1));
        }

        [Test]
        public async Task OrderDiscovered_WhenMissingTransactionIdRepeats_DoesNotInferIdentityFromProof()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            IAPPurchaseOrder first = new IAPPurchaseOrder("order", "", new[] { ProductId }, "test", "receipt", "jws", false, true);
            IAPPurchaseOrder second = new IAPPurchaseOrder("order", "", new[] { ProductId }, "test", "receipt", "jws", false, true);
            store.PublishOrder("token", first);

            store.PublishOrder("token", second);

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
            Assert.That(service.Current.LastError, Is.EqualTo(IAPOrderIdentity.ConflictMessage));
        }

        [Test]
        public async Task OrderDiscovered_WhenRestoredCallbackMatchesPendingOrder_DoesNotDowngradeConfirmation()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            IAPPurchaseOrder pending = CreateOrder("accepted");
            store.PublishOrder("token", pending);
            IAPPurchaseOrder processed = null;
            processor.Handler = (order, token) =>
            {
                processed = order;
                return Task.FromResult(IAPPurchaseProcessingResult.Fulfilled());
            };

            store.PublishOrder("token", CreateOrder("accepted", isRestored: true));

            Assert.That(processed, Is.SameAs(pending));
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "token" }));
        }

        [Test]
        public async Task OrderDiscovered_WhenConflictDiagnosticRepeats_DoesNotReenterChangedIndefinitely()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder("accepted"));
            int notifications = 0;
            service.Changed += snapshot =>
            {
                if (snapshot.LastError == IAPOrderIdentity.ConflictMessage)
                {
                    notifications++;
                    if (notifications < 3)
                    {
                        store.PublishOrder("token", CreateOrder("conflicting"));
                    }
                }
            };

            store.PublishOrder("token", CreateOrder("conflicting"));

            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.LastError, Does.Not.Contain("receipt"));
        }

        [Test]
        public async Task Dispose_WhenConflictingOrderWasRejected_ClearsPendingOwnershipAndDiagnostic()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ControlledProcessingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder("accepted"));
            store.PublishOrder("token", CreateOrder("conflicting"));

            service.Dispose();
            await service.LifetimeReleased;

            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
            Assert.That(service.Current.LastError, Is.Empty);
            Assert.That(store.ConfirmedTokens, Is.Empty);
        }

        [TestCase("other-order", "transaction-accepted", ProductId, "test")]
        [TestCase("accepted", "other-transaction", ProductId, "test")]
        [TestCase("accepted", "transaction-accepted", "other-product", "test")]
        [TestCase("accepted", "transaction-accepted", ProductId, "other-platform")]
        [TestCase("accepted", "", ProductId, "test")]
        public async Task OrderDiscovered_WhenTerminalIdentityConflicts_DoesNotReadmit(
            string orderId, string transactionId, string productId, string platform)
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder("accepted"));
            store.PublishOrder("token", new IAPPurchaseOrder(orderId, transactionId, new[] { productId }, platform,
                "receipt", "jws", false, true));

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(1));
            Assert.That(service.Current.LastError, Is.EqualTo(IAPOrderIdentity.ConflictMessage));
        }

        [TestCase(false, false, 1, 1)]
        [TestCase(false, true, 2, 2)]
        [TestCase(true, false, 2, 1)]
        public async Task OrderDiscovered_WhenTerminalIdentityMatches_RespectsReconciliation(
            bool restored, bool requiresConfirmation, int processCount, int confirmCount)
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            store.PublishOrder("token", CreateOrder("accepted"));
            store.PublishOrder("token", new IAPPurchaseOrder("accepted", "transaction-accepted", new[] { ProductId },
                "test", "updated proof", "updated jws", restored, requiresConfirmation));

            Assert.That(processor.ProcessCount, Is.EqualTo(processCount));
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(confirmCount));
            Assert.That(results, Has.Count.EqualTo(processCount));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task OrderDiscovered_WhenTerminalReplayReentersCompletion_DoesNotReadmit()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            service.PurchaseCompleted += result => store.PublishOrder("token", CreateOrder("accepted"));

            store.PublishOrder("token", CreateOrder("accepted"));

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
            Assert.That(service.Current.LastError, Is.Empty);
        }

        [Test]
        public async Task OrderDiscovered_WhenRestoredTerminalOrderRequiresConfirmation_Reconciles()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder("accepted", isRestored: true));

            store.PublishOrder("token", CreateOrder("accepted"));

            Assert.That(processor.ProcessCount, Is.EqualTo(2));
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "token" }));
        }

        [TestCase(IAPPurchaseProcessingDecision.Deferred)]
        [TestCase(IAPPurchaseProcessingDecision.Rejected)]
        public async Task RetryPendingAsync_WhenNotFulfilled_RunsProcessorAgain(IAPPurchaseProcessingDecision decision)
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor
            {
                ProcessHandler = () => new IAPPurchaseProcessingResult(decision)
            };
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder("accepted"));
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
            Assert.That(store.ConfirmedTokens, Is.Empty);

            processor.ProcessHandler = () => IAPPurchaseProcessingResult.Fulfilled();
            await service.RetryPendingAsync();

            Assert.That(processor.ProcessCount, Is.EqualTo(2));
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "token" }));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RetryPendingAsync_WhenConfirmationFails_DoesNotRepeatFulfillment(bool cancelled)
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            store.ConfirmHandler = (token, cancellation) => cancelled
                ? Task.FromException(new OperationCanceledException())
                : Task.FromException(new InvalidOperationException("confirmation failed"));
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("token", CreateOrder("accepted"));
            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Deferred));
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));

            store.ConfirmHandler = null;
            await service.RetryPendingAsync();

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(2));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task OrderDiscovered_WhenConfirmationRetryIsPending_RejectsConflictingOrder()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            store.ConfirmHandler = (token, cancellation) => Task.FromException(new InvalidOperationException("confirmation failed"));
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder("accepted"));
            store.PublishOrder("token", CreateOrder("conflicting"));

            Assert.That(service.Current.LastError, Is.EqualTo(IAPOrderIdentity.ConflictMessage));
            store.ConfirmHandler = null;
            await service.RetryPendingAsync();

            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(store.ConfirmedTokens, Has.Count.EqualTo(2));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public async Task OrderDiscovered_WhenConfirmationRetryIsPending_PreservesNewRequestOwnership()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            store.ConfirmHandler = (token, cancellation) => Task.FromException(new InvalidOperationException("confirmation failed"));
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("token", CreateOrder("accepted"));
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.ConfirmHandler = null;
            await service.RetryPendingAsync();

            Assert.That(purchase.IsCompleted, Is.False);
            store.PublishOrder("fresh", CreateOrder("fresh"));
            Assert.That((await purchase).OrderId, Is.EqualTo("fresh"));
            Assert.That(processor.ProcessCount, Is.EqualTo(2));
        }

        [Test]
        public void TerminalIdentity_WhenCaptured_DoesNotRetainStoreProof()
        {
            var order = new IAPPurchaseOrder("order", "transaction", new[] { ProductId }, "test", "receipt", "jws", false, true);
            IAPPurchaseOrder identity = IAPOrderIdentity.Capture(order);

            Assert.That(identity.Receipt, Is.Empty);
            Assert.That(identity.AppleJwsRepresentation, Is.Empty);
            Assert.That(IAPOrderIdentity.Matches(identity, order), Is.True);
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
        public async Task Dispose_WhenCancellationCallbackThrows_CompletesPurchaseAndPublishesDisposed()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            var failure = new InvalidOperationException("cancellation callback");
            using var registration = store.InitializationToken.Register(() => throw failure);
            var states = new List<IAPServiceState>();
            service.Changed += snapshot => states.Add(snapshot.State);

            AggregateException error = Assert.Throws<AggregateException>(() => service.Dispose());

            Assert.That(error.Flatten().InnerExceptions, Does.Contain(failure));
            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
            Assert.That(states, Is.EqualTo(new[] { IAPServiceState.Disposed }));
            Assert.That(service.Current.CanPurchase, Is.False);
        }

        [Test]
        public async Task Dispose_WhenUnsubscribeThrows_AttemptsRemainingCleanup()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            var failure = new InvalidOperationException("unsubscribe");
            store.UnsubscribeHandler = name =>
            {
                if (name == nameof(IIAPStore.ProductsChanged))
                {
                    throw failure;
                }
            };

            AggregateException error = Assert.Throws<AggregateException>(() => service.Dispose());

            Assert.That(error.Flatten().InnerExceptions, Does.Contain(failure));
            Assert.That(store.UnsubscribeAttempts, Is.EqualTo(new[]
            {
                nameof(IIAPStore.ProductsChanged), nameof(IIAPStore.OrderDiscovered),
                nameof(IIAPStore.PurchaseFailed), nameof(IIAPStore.Disconnected)
            }));
            Assert.That(store.InitializationToken.IsCancellationRequested, Is.True);
            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
            Assert.That(store.DisposeCount, Is.Zero);
        }

        [Test]
        public async Task Dispose_WhenMultipleCleanupStepsThrow_ReportsAllFailures()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var first = new InvalidOperationException("products unsubscribe");
            var second = new InvalidOperationException("orders unsubscribe");
            var cancellation = new InvalidOperationException("cancellation callback");
            store.UnsubscribeHandler = name =>
            {
                if (name == nameof(IIAPStore.ProductsChanged))
                {
                    throw first;
                }

                if (name == nameof(IIAPStore.OrderDiscovered))
                {
                    throw second;
                }
            };
            using var registration = store.InitializationToken.Register(() => throw cancellation);

            AggregateException error = Assert.Throws<AggregateException>(() => service.Dispose());

            Assert.That(error.Flatten().InnerExceptions, Is.EquivalentTo(new[] { first, second, cancellation }));
            Assert.That(store.UnsubscribeAttempts, Has.Count.EqualTo(4));
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
        }

        [Test]
        public async Task Dispose_WhenCancellationCallbackReenters_DoesNotRepeatCleanup()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            int cancellationCount = 0;
            int disposedCount = 0;
            service.Changed += snapshot =>
            {
                if (snapshot.State == IAPServiceState.Disposed)
                {
                    disposedCount++;
                }
            };
            using var registration = store.InitializationToken.Register(() =>
            {
                cancellationCount++;
                service.Dispose();
            });

            service.Dispose();

            Assert.That(cancellationCount, Is.EqualTo(1));
            Assert.That(disposedCount, Is.EqualTo(1));
            Assert.That(store.UnsubscribeAttempts, Has.Count.EqualTo(4));
        }

        [Test]
        public async Task Dispose_AfterCleanupFailure_DoesNotRepeatTerminalCleanup()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            int disposedCount = 0;
            service.Changed += snapshot =>
            {
                if (snapshot.State == IAPServiceState.Disposed)
                {
                    disposedCount++;
                }
            };
            store.UnsubscribeHandler = _ => throw new InvalidOperationException("unsubscribe");

            Assert.Throws<AggregateException>(() => service.Dispose());
            Assert.DoesNotThrow(() => service.Dispose());

            Assert.That(store.UnsubscribeAttempts, Has.Count.EqualTo(4));
            Assert.That(disposedCount, Is.EqualTo(1));
            Assert.That(store.DisposeCount, Is.Zero);
        }

        [Test]
        public async Task Dispose_WhenInitializationAndPurchaseArePending_ReleasesBothDespiteCleanupFailure()
        {
            ControlledStore store = CreateStore(true);
            store.IsDegradedValue = true;
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            store.InitializeHandler = _ => gate.Task;
            Task initialization = service.InitializeAsync();
            var failure = new InvalidOperationException("cancellation callback");
            using var registration = store.InitializationToken.Register(() => throw failure);

            try
            {
                AggregateException error = Assert.Throws<AggregateException>(() => service.Dispose());

                Assert.That(error.Flatten().InnerExceptions, Does.Contain(failure));
                Assert.CatchAsync<OperationCanceledException>(async () => await initialization.ConfigureAwait(false));
                Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
                Assert.That(gate.Task.IsCompleted, Is.False);
                Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
            }
            finally
            {
                gate.TrySetResult(true);
            }
        }

        [Test]
        public void PurchaseAsync_AfterDisposal_RejectsNewOperation()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            service.Dispose();

            Assert.ThrowsAsync<ObjectDisposedException>(async () => await service.PurchaseAsync(ProductId).ConfigureAwait(false));
            Assert.That(store.PurchaseCount, Is.Zero);
        }

        [Test]
        public void RestoreAsync_AfterDisposal_RejectsNewOperation()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            service.Dispose();

            Assert.ThrowsAsync<ObjectDisposedException>(async () => await service.RestoreAsync().ConfigureAwait(false));
            Assert.That(store.RestoreCount, Is.Zero);
        }

        [Test]
        public void RetryPendingAsync_AfterDisposal_RejectsNewOperation()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            service.Dispose();

            Assert.ThrowsAsync<ObjectDisposedException>(async () => await service.RetryPendingAsync().ConfigureAwait(false));
        }

        [Test]
        public async Task OrderDiscovered_WhenObserverDisposes_DoesNotThrow()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingOrderCount > 0)
                {
                    service.Dispose();
                }
            };

            Assert.DoesNotThrow(() => store.PublishOrder("disposed-order", CreateOrder()));
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
        }

        [Test]
        public async Task OrderDiscovered_WhenObserverDisposes_DoesNotStartProcessor()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            service.Changed += snapshot =>
            {
                if (snapshot.PendingOrderCount > 0)
                {
                    service.Dispose();
                }
            };

            store.PublishOrder("disposed-order", CreateOrder());

            Assert.That(processor.ProcessCount, Is.Zero);
            Assert.That(store.ConfirmedTokens, Is.Empty);
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
        }

        [Test]
        public void Changed_WhenObserverDisposes_StopsNonTerminalNotification()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            var states = new List<IAPServiceState>();
            service.Changed += snapshot =>
            {
                if (snapshot.State == IAPServiceState.Initializing)
                {
                    service.Dispose();
                }
            };
            service.Changed += snapshot => states.Add(snapshot.State);

            Assert.CatchAsync<OperationCanceledException>(async () => await service.InitializeAsync().ConfigureAwait(false));

            Assert.That(states, Is.EqualTo(new[] { IAPServiceState.Disposed }));
            Assert.That(store.InitializeCount, Is.Zero);
        }

        [Test]
        public async Task PurchaseCompleted_WhenObserverDisposes_StopsRemainingObservers()
        {
            ControlledStore store = CreateStore(false);
            using IAPService service = CreateService(store);
            int laterObserverCount = 0;
            service.PurchaseCompleted += _ => service.Dispose();
            service.PurchaseCompleted += _ => laterObserverCount++;

            IAPPurchaseResult result = await service.PurchaseAsync(ProductId);

            Assert.That(result.Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
            Assert.That(laterObserverCount, Is.Zero);
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
        }

        [Test]
        public async Task ProductsChanged_WhenStoreGetterDisposes_DoesNotOverwriteDisposedState()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            store.CanPurchaseHandler = () =>
            {
                service.Dispose();
                return true;
            };

            store.PublishProducts();

            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
            Assert.That(service.Current.CanPurchase, Is.False);
        }

        [Test]
        public async Task Dispose_WhenNoWorkerIsActive_ReleasesLifetimeImmediately()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();

            service.Dispose();

            Assert.That(service.LifetimeReleased.IsCompleted, Is.True);
            await service.LifetimeReleased;
        }

        [Test]
        public async Task Dispose_WhenInitializationWorkerIsActive_DefersLifetimeRelease()
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.InitializeHandler = _ => gate.Task;
            using IAPService service = CreateService(store);
            Task initialization = service.InitializeAsync();

            try
            {
                service.Dispose();

                Assert.CatchAsync<OperationCanceledException>(async () => await initialization.ConfigureAwait(false));
                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
                Assert.That(store.InitializationToken.IsCancellationRequested, Is.True);
                Assert.DoesNotThrow(() => { _ = store.InitializationToken.WaitHandle; });
            }
            finally
            {
                gate.TrySetResult(true);
            }

            await service.LifetimeReleased;
            Assert.Throws<ObjectDisposedException>(() => { _ = store.InitializationToken.WaitHandle; });
        }

        [Test]
        public async Task Dispose_WhenPurchaseDispatchIsActive_DefersLifetimeRelease()
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.PurchaseHandler = _ => gate.Task;
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            try
            {
                service.Dispose();

                Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
                Assert.That(store.PurchaseToken.IsCancellationRequested, Is.True);
            }
            finally
            {
                gate.TrySetResult(true);
            }

            await service.LifetimeReleased;
        }

        [Test]
        public async Task Dispose_WhenProcessorIsActive_DefersLifetimeRelease()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("processing-order", CreateOrder());

            try
            {
                service.Dispose();

                Assert.That(processor.ProcessCount, Is.EqualTo(1));
                Assert.That(processor.ProcessingToken.IsCancellationRequested, Is.True);
                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
            }
            finally
            {
                processor.Complete(IAPPurchaseProcessingResult.Deferred("test shutdown"));
            }

            await service.LifetimeReleased;
        }

        [Test]
        public async Task OrderProcessing_WhenFulfillmentFinishesAfterDisposal_DoesNotConfirm()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PublishOrder("late-fulfillment", CreateOrder());

            service.Dispose();
            processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            await service.LifetimeReleased;

            Assert.That(store.ConfirmedTokens, Is.Empty);
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
        }

        [Test]
        public async Task RestoreAsync_WhenServiceDisposes_ReceivesLifetimeCancellation()
        {
            var gate = new TaskCompletionSource<IAPRestoreResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.RestoreHandler = _ => gate.Task;
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPRestoreResult> restore = service.RestoreAsync();

            try
            {
                service.Dispose();

                Assert.That(store.RestoreToken.IsCancellationRequested, Is.True);
                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
            }
            finally
            {
                gate.TrySetResult(new IAPRestoreResult(true));
            }

            Assert.CatchAsync<OperationCanceledException>(async () => await restore.ConfigureAwait(false));
            await service.LifetimeReleased;
        }

        [Test]
        public async Task Dispose_WhenMultipleWorkersAreActive_ReleasesLifetimeAfterLastWorker()
        {
            var purchaseGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var restoreGate = new TaskCompletionSource<IAPRestoreResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.PurchaseHandler = _ => purchaseGate.Task;
            store.RestoreHandler = _ => restoreGate.Task;
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            Task<IAPRestoreResult> restore = service.RestoreAsync();

            try
            {
                service.Dispose();
                restoreGate.TrySetResult(new IAPRestoreResult(true));

                Assert.CatchAsync<OperationCanceledException>(async () => await restore.ConfigureAwait(false));
                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
                Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
            }
            finally
            {
                purchaseGate.TrySetResult(true);
                restoreGate.TrySetResult(new IAPRestoreResult(true));
            }

            await service.LifetimeReleased;
        }

        [Test]
        public async Task Dispose_WhenWorkerFinishesDuringCancellation_DefersReleaseUntilCancelReturns()
        {
            var restoreGate = new TaskCompletionSource<IAPRestoreResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var cancellationEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseCancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.RestoreHandler = _ => restoreGate.Task;
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPRestoreResult> restore = service.RestoreAsync();
            using var registration = store.InitializationToken.Register(() =>
            {
                cancellationEntered.TrySetResult(true);
                releaseCancellation.Task.GetAwaiter().GetResult();
            });

            Task disposal = Task.Run(() => service.Dispose());
            try
            {
                await cancellationEntered.Task;
                restoreGate.TrySetResult(new IAPRestoreResult(true));
                Assert.CatchAsync<OperationCanceledException>(async () => await restore.ConfigureAwait(false));

                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
                Assert.DoesNotThrow(() => { _ = store.InitializationToken.WaitHandle; });
            }
            finally
            {
                restoreGate.TrySetResult(new IAPRestoreResult(true));
                releaseCancellation.TrySetResult(true);
                await disposal;
            }

            await service.LifetimeReleased;
        }

        [Test]
        public async Task PurchaseAsync_WhenNewOrderArrives_CompletesCapturedOwner()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishOrder("new-token", CreateOrder("new-order"));
            IAPPurchaseResult result = await purchase;

            Assert.That(result.OrderId, Is.EqualTo("new-order"));
            Assert.That(result.Succeeded, Is.True);
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "new-token" }));
        }

        [Test]
        public async Task OrderDiscovered_WhenRestored_DoesNotCompleteInteractivePurchase()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishOrder("restored-token", CreateOrder("restored-order", true));
            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].IsRestored, Is.True);
            Assert.That(store.ConfirmedTokens, Is.Empty);

            store.PublishOrder("fresh-token", CreateOrder("fresh-order"));

            Assert.That((await purchase).OrderId, Is.EqualTo("fresh-order"));
            Assert.That(store.ConfirmedTokens, Is.EqualTo(new[] { "fresh-token" }));
        }

        [Test]
        public async Task OrderProcessing_WhenOriginalRequestEnds_DoesNotCompleteNewRequest()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;

            Task<IAPPurchaseResult> first = service.PurchaseAsync(ProductId);
            store.PublishOrder("first-token", CreateOrder("first-order"));
            Task processing = service.RetryPendingAsync();
            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Failed, "correlated failure", "first-token", false, true));
            Assert.That((await first).Status, Is.EqualTo(IAPPurchaseStatus.Failed));
            Task<IAPPurchaseResult> second = service.PurchaseAsync(ProductId);

            processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            await processing;

            Assert.That(results.Exists(result => result.OrderId == "first-order" && result.Succeeded), Is.True);
            store.PublishOrder("second-token", CreateOrder("second-order"));
            Assert.That((await second).OrderId, Is.EqualTo("second-order"));
        }

        [Test]
        public async Task RetryPendingAsync_WhenOrderWasAlreadyAssociated_DoesNotRebindToNewPurchase()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            processor.ProcessHandler = () => processor.ProcessCount == 1
                ? IAPPurchaseProcessingResult.Deferred("retry")
                : IAPPurchaseProcessingResult.Fulfilled();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();

            Task<IAPPurchaseResult> first = service.PurchaseAsync(ProductId);
            IAPPurchaseOrder previous = CreateOrder("previous-order");
            store.PublishOrder("previous-token", previous);
            Assert.That((await first).Status, Is.EqualTo(IAPPurchaseStatus.Deferred));
            Task<IAPPurchaseResult> second = service.PurchaseAsync(ProductId);

            await service.RetryPendingAsync();
            Assert.That(store.ConfirmedTokens, Does.Contain("previous-token"));
            store.PublishOrder("previous-token", previous);
            store.PublishOrder("new-token", CreateOrder("new-order"));

            Assert.That((await second).OrderId, Is.EqualTo("new-order"));
        }

        [Test]
        public async Task OrderDiscovered_WithoutRequest_FulfillsWithoutClaimingFuturePurchase()
        {
            ControlledStore store = CreateStore(true);
            var processor = new ImmediateProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            IAPPurchaseOrder old = CreateOrder("old-order");

            store.PublishOrder("old-token", old);
            Assert.That(processor.ProcessCount, Is.EqualTo(1));
            Assert.That(results[0].OrderId, Is.EqualTo("old-order"));
            Assert.That(store.ConfirmedTokens, Does.Contain("old-token"));

            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("old-token", old);
            store.PublishOrder("fresh-token", CreateOrder("fresh-order"));

            Assert.That((await purchase).OrderId, Is.EqualTo("fresh-order"));
        }

        [Test]
        public async Task PurchaseAsync_WhenCallerCancels_KeepsAcceptedOwnerUntilOrderCompletes()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            using var cancellation = new CancellationTokenSource();
            Task<IAPPurchaseResult> waiting = service.PurchaseAsync(ProductId, cancellation.Token);
            cancellation.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () => await waiting.ConfigureAwait(false));
            IAPPurchaseResult duplicate = await service.PurchaseAsync(ProductId);
            Assert.That(duplicate.Status, Is.EqualTo(IAPPurchaseStatus.Failed));
            Assert.That(store.PurchaseCount, Is.EqualTo(1));

            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            store.PublishOrder("accepted-token", CreateOrder("accepted-order"));

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].OrderId, Is.EqualTo("accepted-order"));
            Assert.That(results[0].Succeeded, Is.True);

            Task<IAPPurchaseResult> next = service.PurchaseAsync(ProductId);
            store.PublishOrder("next-token", CreateOrder("next-order"));
            Assert.That((await next).OrderId, Is.EqualTo("next-order"));
        }

        [Test]
        public async Task OrderDiscovered_WhenMultipleProducts_DoesNotClaimIndependentRequests()
        {
            const string secondProductId = "coins_large";
            ControlledStore store = CreateStore(true);
            store.ProductsValue = new[]
            {
                store.ProductsValue[0],
                new IAPProductSnapshot(
                    secondProductId, IAPProductType.Consumable, IAPProductAvailability.Available,
                    "More coins", string.Empty, "$1.99", 1.99m, "USD")
            };
            using var service = new IAPService(store, new ImmediateProcessor(), new[]
            {
                new IAPProductDefinition(ProductId, IAPProductType.Consumable),
                new IAPProductDefinition(secondProductId, IAPProductType.Consumable)
            });
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;

            Task<IAPPurchaseResult> first = service.PurchaseAsync(ProductId);
            Task<IAPPurchaseResult> second = service.PurchaseAsync(secondProductId);
            store.PublishOrder("multi-token", CreateOrder("multi-order", productIds: new[] { ProductId, secondProductId }));

            Assert.That(results, Has.Count.EqualTo(2));
            Assert.That(store.ConfirmedTokens, Does.Contain("multi-token"));
            store.PublishOrder("first-token", CreateOrder("first-order"));
            store.PublishOrder("second-token", CreateOrder("second-order", productIds: new[] { secondProductId }));

            Assert.That((await first).OrderId, Is.EqualTo("first-order"));
            Assert.That((await second).OrderId, Is.EqualTo("second-order"));
        }

        [Test]
        public async Task Dispose_WhenOrderHasCapturedOwner_ReleasesRequestWithoutLateResult()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("bound-token", CreateOrder("bound-order"));

            try
            {
                service.Dispose();
                Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
                Assert.That(service.Current.PendingOrderCount, Is.Zero);
            }
            finally
            {
                processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            }

            await service.LifetimeReleased;
            Assert.That(results, Is.Empty);
            Assert.That(store.ConfirmedTokens, Is.Empty);
        }

        [TestCase(false, IAPPurchaseStatus.Failed)]
        [TestCase(true, IAPPurchaseStatus.Cancelled)]
        public async Task PurchaseAsync_WhenDispatchFailsBeforeOrder_CompletesRequest(bool cancelled, IAPPurchaseStatus expected)
        {
            ControlledStore store = CreateStore(true);
            store.PurchaseHandler = _ => Task.FromException(CreateDispatchFailure(cancelled));
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;

            IAPPurchaseResult result = await service.PurchaseAsync(ProductId);

            Assert.That(result.Status, Is.EqualTo(expected));
            Assert.That(results, Is.EqualTo(new[] { result }));

            store.PurchaseHandler = null;
            Task<IAPPurchaseResult> next = service.PurchaseAsync(ProductId);
            store.PublishOrder("next-token", CreateOrder("next-order"));
            Assert.That((await next).OrderId, Is.EqualTo("next-order"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task PurchaseAsync_WhenDispatchFailsAfterOrderCapture_PreservesOrderOwner(bool cancelled)
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            store.PurchaseHandler = _ =>
            {
                store.PublishOrder("captured-token", CreateOrder("captured-order"));
                return Task.FromException(CreateDispatchFailure(cancelled));
            };

            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            Task processing = service.RetryPendingAsync();

            try
            {
                Assert.That(processor.ProcessCount, Is.EqualTo(1));
                Assert.That(results, Is.Empty);
                Assert.That(purchase.IsCompleted, Is.False);
                Assert.That((await service.PurchaseAsync(ProductId)).Status, Is.EqualTo(IAPPurchaseStatus.Failed));
                Assert.That(store.PurchaseCount, Is.EqualTo(1));
            }
            finally
            {
                processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
                await processing;
            }

            IAPPurchaseResult result = await purchase;
            Assert.That(result.OrderId, Is.EqualTo("captured-order"));
            Assert.That(result.Succeeded, Is.True);
        }

        [Test]
        public async Task PurchaseAsync_WhenOldDispatchFailsAfterReentrantNextPurchase_DoesNotCompleteNewRequest()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> next = null;
            store.PurchaseHandler = _ =>
            {
                if (store.PurchaseCount == 1)
                {
                    store.PublishOrder("first-token", CreateOrder("first-order"));
                    next = service.PurchaseAsync(ProductId);
                    return Task.FromException(CreateDispatchFailure(false));
                }

                return Task.CompletedTask;
            };

            IAPPurchaseResult first = await service.PurchaseAsync(ProductId);

            Assert.That(first.OrderId, Is.EqualTo("first-order"));
            Assert.That(next, Is.Not.Null);
            Assert.That(next.IsCompleted, Is.False);
            Assert.That(store.PurchaseCount, Is.EqualTo(2));
            store.PublishOrder("next-token", CreateOrder("next-order"));
            Assert.That((await next).OrderId, Is.EqualTo("next-order"));
        }

        [Test]
        public async Task PurchaseAsync_WhenCapturedOrderIsDeferred_ReportsOrderResultInsteadOfDispatchFailure()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            store.PurchaseHandler = _ =>
            {
                store.PublishOrder("deferred-token", CreateOrder("deferred-order"));
                return Task.FromException(CreateDispatchFailure(false));
            };

            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            Task processing = service.RetryPendingAsync();
            processor.Complete(IAPPurchaseProcessingResult.Deferred("retry required"));
            await processing;

            IAPPurchaseResult result = await purchase;
            Assert.That(result.Status, Is.EqualTo(IAPPurchaseStatus.Deferred));
            Assert.That(result.OrderId, Is.EqualTo("deferred-order"));
            Assert.That(result.Message, Is.EqualTo("retry required"));
            Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
            Assert.That(store.ConfirmedTokens, Is.Empty);
        }

        [Test]
        public async Task Dispose_WhenDispatchAndProcessingAreActive_ReleasesRequestAndWaitsForWorkers()
        {
            var dispatch = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ControlledStore store = CreateStore(true);
            store.PurchaseHandler = _ => dispatch.Task;
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("active-token", CreateOrder("active-order"));
            Task processing = service.RetryPendingAsync();

            try
            {
                service.Dispose();
                Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
                Assert.That(service.LifetimeReleased.IsCompleted, Is.False);
                dispatch.TrySetException(CreateDispatchFailure(false));
            }
            finally
            {
                dispatch.TrySetResult(true);
                processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            }

            await processing;
            await service.LifetimeReleased;
            Assert.That(results, Is.Empty);
            Assert.That(store.ConfirmedTokens, Is.Empty);
        }

        private static Exception CreateDispatchFailure(bool cancelled)
        {
            return cancelled
                ? (Exception)new OperationCanceledException("dispatch cancelled")
                : new InvalidOperationException("dispatch failed");
        }

        [Test]
        public async Task StoreFailure_WhenHistoricalDeferred_DoesNotCompleteActiveRequest()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Deferred, "historical", "historical-token", true, true));

            Assert.That(results, Has.Count.EqualTo(1));
            Assert.That(results[0].Status, Is.EqualTo(IAPPurchaseStatus.Deferred));
            store.PublishOrder("historical-token", CreateOrder("historical-order"));
            store.PublishOrder("new-token", CreateOrder("new-order"));
            Assert.That((await purchase).OrderId, Is.EqualTo("new-order"));
        }

        [Test]
        public async Task StoreFailure_WhenNewDeferredTokenArrives_CompletesCandidateRequest()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Deferred, "awaiting approval", "deferred-token", false, true));

            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Deferred));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);
            Assert.That(store.ConfirmedTokens, Is.Empty);
        }

        [Test]
        public async Task StoreFailure_WhenTokenRepeats_DoesNotCompleteNextRequest()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var failure = new IAPStorePurchaseFailure(ProductId, IAPPurchaseStatus.Failed, "failed", "old-token", false, true);

            Task<IAPPurchaseResult> first = service.PurchaseAsync(ProductId);
            store.PublishFailure(failure);
            Assert.That((await first).Status, Is.EqualTo(IAPPurchaseStatus.Failed));

            Task<IAPPurchaseResult> second = service.PurchaseAsync(ProductId);
            store.PublishFailure(failure);
            store.PublishOrder("new-token", CreateOrder("new-order"));
            Assert.That((await second).OrderId, Is.EqualTo("new-order"));
        }

        [Test]
        public async Task OrderDiscovered_WhenDeferredTokenBecomesPending_DoesNotRebindRequest()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();

            Task<IAPPurchaseResult> first = service.PurchaseAsync(ProductId);
            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Deferred, "awaiting approval", "deferred-token", false, true));
            Assert.That((await first).Status, Is.EqualTo(IAPPurchaseStatus.Deferred));

            Task<IAPPurchaseResult> second = service.PurchaseAsync(ProductId);
            store.PublishOrder("deferred-token", CreateOrder("approved-order"));
            Assert.That(store.ConfirmedTokens, Does.Contain("deferred-token"));

            store.PublishOrder("new-token", CreateOrder("new-order"));
            Assert.That((await second).OrderId, Is.EqualTo("new-order"));
        }

        [Test]
        public async Task StoreFailure_WhenKnownTokenHasOwner_OnlyCompletesMatchingOwner()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> first = service.PurchaseAsync(ProductId);
            store.PublishOrder("bound-token", CreateOrder("bound-order"));
            Task processing = service.RetryPendingAsync();
            var failure = new IAPStorePurchaseFailure(ProductId, IAPPurchaseStatus.Failed, "failed", "bound-token", false, true);

            try
            {
                store.PublishFailure(new IAPStorePurchaseFailure(
                    ProductId, IAPPurchaseStatus.Failed, "unrelated", "unrelated-token", false, true));
                Assert.That(first.IsCompleted, Is.False);
                store.PublishFailure(new IAPStorePurchaseFailure(
                    "other-product", IAPPurchaseStatus.Failed, "mismatch", "bound-token", false, true));
                Assert.That(first.IsCompleted, Is.False);

                store.PublishFailure(failure);
                Assert.That((await first).Status, Is.EqualTo(IAPPurchaseStatus.Failed));
                Task<IAPPurchaseResult> second = service.PurchaseAsync(ProductId);
                store.PublishFailure(failure);
                processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
                await processing;
                store.PublishOrder("new-token", CreateOrder("new-order"));
                Assert.That((await second).OrderId, Is.EqualTo("new-order"));
            }
            finally
            {
                processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
                await processing;
            }
        }

        [Test]
        public async Task StoreFailure_WhenMultiProduct_DoesNotClaimSingleProductRequest()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Failed, "multiple products", "multi-token", false, false));
            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Failed, "multiple products", null, false, false));

            store.PublishOrder("new-token", CreateOrder("new-order"));
            Assert.That((await purchase).OrderId, Is.EqualTo("new-order"));
        }

        [TestCase(IAPPurchaseStatus.Failed)]
        [TestCase(IAPPurchaseStatus.Cancelled)]
        [TestCase(IAPPurchaseStatus.Deferred)]
        public async Task StoreFailure_WhenIdentityMissingAndRequestIsBound_DoesNotCompleteOwner(IAPPurchaseStatus status)
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("bound-token", CreateOrder("bound-order"));
            Task processing = service.RetryPendingAsync();
            try
            {
                store.PublishFailure(new IAPStorePurchaseFailure(ProductId, status, "uncorrelated callback"));
                Assert.That(purchase.IsCompleted, Is.False);
                Assert.That(service.Current.PendingOrderCount, Is.EqualTo(1));
            }
            finally
            {
                processor.Complete(IAPPurchaseProcessingResult.Fulfilled());
            }

            await processing;
            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Succeeded));
            Assert.That((await purchase).OrderId, Is.EqualTo("bound-order"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task StoreFailure_WhenTokenlessAndUnbound_RespectsHistoricalOrigin(bool isHistorical)
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishFailure(
                new IAPStorePurchaseFailure(ProductId, IAPPurchaseStatus.Deferred, "no identity", null, isHistorical, true));

            if (isHistorical)
            {
                Assert.That(purchase.IsCompleted, Is.False);
                store.PublishOrder("new-token", CreateOrder("new-order"));
                Assert.That((await purchase).OrderId, Is.EqualTo("new-order"));
            }
            else
            {
                Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Deferred));
            }
        }

        [Test]
        public async Task StoreFailure_WhenNormalizedTokenMatchesCapturedOwner_CompletesThatRequest()
        {
            ControlledStore store = CreateStore(true);
            var processor = new BlockingProcessor();
            using IAPService service = CreateService(store, processor);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("transaction", CreateOrder("bound-order"));
            Task processing = service.RetryPendingAsync();
            try
            {
                store.PublishFailure(
                    new IAPStorePurchaseFailure(ProductId, IAPPurchaseStatus.Failed, "correlated", "  transaction  ", false, true));
                Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Failed));
            }
            finally
            {
                processor.Complete(IAPPurchaseProcessingResult.Deferred("retry"));
            }

            await processing;
        }

        [Test]
        public async Task StoreFailure_WhenIdentityMissing_RetainsLegacyProductMatching()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Deferred, "historical without token", null, true, true));
            store.PublishFailure(new IAPStorePurchaseFailure(ProductId, IAPPurchaseStatus.Cancelled, "legacy cancellation"));

            IAPPurchaseResult result = await purchase;
            Assert.That(result.Status, Is.EqualTo(IAPPurchaseStatus.Cancelled));
            Assert.That(result.Message, Is.EqualTo("legacy cancellation"));
        }

        [Test]
        public void StoreFailure_AfterDisposal_DoesNotPublishResult()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;
            store.UnsubscribeHandler = eventName =>
            {
                if (eventName == nameof(IIAPStore.PurchaseFailed))
                {
                    throw new InvalidOperationException("unsubscribe failed");
                }
            };

            Assert.Throws<AggregateException>(() => service.Dispose());
            store.PublishFailure(new IAPStorePurchaseFailure(
                ProductId, IAPPurchaseStatus.Deferred, "late callback", "late-token", false, true));

            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Disposed));
            Assert.That(results, Is.Empty);
        }

        [Test]
        public async Task PurchaseAsync_WithTimeout_WhenOrderArrives_ReturnsActualResult()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store, purchaseWaitTimeout: TimeSpan.FromSeconds(120));
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);
            store.PublishOrder("order-token", CreateOrder("order"));

            Assert.That((await purchase).Succeeded, Is.True);
            Assert.That(store.ConfirmedTokens, Does.Contain("order-token"));
        }

        [Test]
        public async Task PurchaseAsync_WhenWaitExpires_ReturnsDeferredAndRetainsOwnership()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store, purchaseWaitTimeout: TimeSpan.FromSeconds(1));
            await service.InitializeAsync();
            var results = new List<IAPPurchaseResult>();
            service.PurchaseCompleted += results.Add;

            IAPPurchaseResult waitingResult = await service.PurchaseAsync(ProductId);

            Assert.That(waitingResult.Status, Is.EqualTo(IAPPurchaseStatus.Deferred));
            Assert.That(service.Current.HasActivePurchase(ProductId), Is.True);
            Assert.That(results, Is.Empty);
            Assert.That(store.PurchaseToken.IsCancellationRequested, Is.False);
            Assert.That(store.ConfirmedTokens, Is.Empty);
            Assert.That((await service.PurchaseAsync(ProductId)).Status, Is.EqualTo(IAPPurchaseStatus.Failed));
            Assert.That(store.PurchaseCount, Is.EqualTo(1));

            store.PublishOrder("late-token", CreateOrder("late-order"));

            Assert.That(store.ConfirmedTokens, Does.Contain("late-token"));
            Assert.That(results.Exists(result => result.OrderId == "late-order" && result.Succeeded), Is.True);

            Task<IAPPurchaseResult> next = service.PurchaseAsync(ProductId);
            store.PublishOrder("next-token", CreateOrder("next-order"));
            Assert.That((await next).OrderId, Is.EqualTo("next-order"));
        }

        [Test]
        public async Task PurchaseAsync_WithTimeout_WhenCallerCancels_PreservesCallerCancellation()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store, purchaseWaitTimeout: TimeSpan.FromSeconds(120));
            await service.InitializeAsync();
            using var caller = new CancellationTokenSource();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId, caller.Token);
            caller.Cancel();

            Assert.CatchAsync<OperationCanceledException>(async () => await purchase.ConfigureAwait(false));
            Assert.That(service.Current.HasActivePurchase(ProductId), Is.True);
            Assert.That(store.PurchaseToken.IsCancellationRequested, Is.False);
            Assert.That((await service.PurchaseAsync(ProductId)).Status, Is.EqualTo(IAPPurchaseStatus.Failed));

            store.PublishOrder("accepted-token", CreateOrder("accepted-order"));
            Assert.That(store.ConfirmedTokens, Does.Contain("accepted-token"));
        }

        [Test]
        public async Task PurchaseAsync_WithTimeout_WhenServiceDisposes_ReturnsUnavailable()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store, purchaseWaitTimeout: TimeSpan.FromSeconds(120));
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            service.Dispose();

            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
            await service.LifetimeReleased;
        }

        [Test]
        public async Task PurchaseAsync_WithDefaultConfiguration_WaitsForStoreResult()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            Assert.That(purchase.IsCompleted, Is.False);
            store.PublishOrder("default-token", CreateOrder("default-order"));
            Assert.That((await purchase).OrderId, Is.EqualTo("default-order"));
        }

        [TestCase(0)]
        [TestCase(301)]
        public void IAPModule_WhenPurchaseWaitTimeoutInvalid_RejectsDuration(int seconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new IAPModule(TimeSpan.FromSeconds(seconds)));
        }

        [Test]
        public async Task ActivePurchaseSnapshot_WhenRequestStartsAndCompletes_PublishesOwnershipChanges()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var snapshots = new List<IAPServiceSnapshot>();
            service.Changed += snapshots.Add;

            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            Assert.That(snapshots, Has.Count.EqualTo(1));
            Assert.That(snapshots[0].HasActivePurchase(ProductId), Is.True);
            Assert.That(service.Current.ActivePurchaseProductIds, Is.EqualTo(new[] { ProductId }));
            Assert.That(service.Current.PendingOrderCount, Is.Zero);

            store.PublishOrder("new-token", CreateOrder("new-order"));

            Assert.That((await purchase).Succeeded, Is.True);
            Assert.That(snapshots[snapshots.Count - 1].ActivePurchaseProductIds, Is.Empty);
            Assert.That(service.Current.HasActivePurchase(ProductId), Is.False);
            Assert.That(snapshots[0].HasActivePurchase(ProductId), Is.True);
        }

        [Test]
        public async Task ActivePurchaseSnapshot_WhenStoreFailureCompletesRequest_PublishesRelease()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var snapshots = new List<IAPServiceSnapshot>();
            service.Changed += snapshots.Add;
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.PublishFailure(new IAPStorePurchaseFailure(ProductId, IAPPurchaseStatus.Cancelled));

            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Cancelled));
            Assert.That(snapshots, Has.Count.EqualTo(2));
            Assert.That(snapshots[1].ActivePurchaseProductIds, Is.Empty);
        }

        [Test]
        public async Task ActivePurchaseSnapshot_WhenDispatchFails_PublishesRelease()
        {
            ControlledStore store = CreateStore(true);
            store.PurchaseHandler = _ => Task.FromException(new InvalidOperationException("dispatch failed"));
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var snapshots = new List<IAPServiceSnapshot>();
            service.Changed += snapshots.Add;

            Assert.That((await service.PurchaseAsync(ProductId)).Status, Is.EqualTo(IAPPurchaseStatus.Failed));
            Assert.That(snapshots, Has.Count.EqualTo(2));
            Assert.That(snapshots[0].HasActivePurchase(ProductId), Is.True);
            Assert.That(snapshots[1].HasActivePurchase(ProductId), Is.False);
        }

        [Test]
        public async Task ActivePurchaseSnapshot_WhenDisconnectedReinitializedAndRestored_RetainsRequest()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            store.Disconnect("offline");
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Degraded));
            Assert.That(service.Current.CanPurchase, Is.False);
            Assert.That(service.Current.HasActivePurchase(ProductId), Is.True);

            store.CanPurchaseValue = true;
            await service.InitializeAsync();
            Assert.That(service.Current.State, Is.EqualTo(IAPServiceState.Ready));
            Assert.That(service.Current.HasActivePurchase(ProductId), Is.True);

            Assert.That((await service.RestoreAsync()).RequestSucceeded, Is.True);
            Assert.That(service.Current.HasActivePurchase(ProductId), Is.True);
            store.PublishOrder("historical-token", CreateOrder("historical-order", true));
            Assert.That(service.Current.HasActivePurchase(ProductId), Is.True);

            store.PublishOrder("late-token", CreateOrder("late-order"));
            Assert.That((await purchase).OrderId, Is.EqualTo("late-order"));
            Assert.That(service.Current.ActivePurchaseProductIds, Is.Empty);
        }

        [Test]
        public async Task ActivePurchaseSnapshot_WhenObserverDisposesBeforeDispatch_DoesNotStartStorePurchase()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            service.Changed += snapshot =>
            {
                if (snapshot.HasActivePurchase(ProductId))
                {
                    service.Dispose();
                }
            };

            IAPPurchaseResult result = await service.PurchaseAsync(ProductId);

            Assert.That(result.Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
            Assert.That(store.PurchaseCount, Is.Zero);
            Assert.That(service.Current.ActivePurchaseProductIds, Is.Empty);
            await service.LifetimeReleased;
        }

        [Test]
        public async Task ActivePurchaseSnapshot_WhenCompletionObserverStartsNextRequest_PublishesCurrentOwnership()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            Task<IAPPurchaseResult> next = null;
            var snapshots = new List<IAPServiceSnapshot>();
            service.Changed += snapshots.Add;
            service.PurchaseCompleted += result =>
            {
                if (result.OrderId == "first-order")
                {
                    next = service.PurchaseAsync(ProductId);
                }
            };

            Task<IAPPurchaseResult> first = service.PurchaseAsync(ProductId);
            store.PublishOrder("first-token", CreateOrder("first-order"));

            Assert.That((await first).Succeeded, Is.True);
            Assert.That(next, Is.Not.Null);
            Assert.That(snapshots[snapshots.Count - 1].HasActivePurchase(ProductId), Is.True);
            store.PublishOrder("second-token", CreateOrder("second-order"));
            Assert.That((await next).OrderId, Is.EqualTo("second-order"));
            Assert.That(snapshots[snapshots.Count - 1].ActivePurchaseProductIds, Is.Empty);
        }

        [Test]
        public async Task ActivePurchaseSnapshot_WhenDisposed_PublishesEmptyOwnershipOnce()
        {
            ControlledStore store = CreateStore(true);
            using IAPService service = CreateService(store);
            await service.InitializeAsync();
            var snapshots = new List<IAPServiceSnapshot>();
            service.Changed += snapshots.Add;
            Task<IAPPurchaseResult> purchase = service.PurchaseAsync(ProductId);

            service.Dispose();

            Assert.That((await purchase).Status, Is.EqualTo(IAPPurchaseStatus.Unavailable));
            Assert.That(snapshots, Has.Count.EqualTo(2));
            Assert.That(snapshots[1].State, Is.EqualTo(IAPServiceState.Disposed));
            Assert.That(snapshots[1].ActivePurchaseProductIds, Is.Empty);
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
            ControlledStore store, IIAPPurchaseProcessor processor = null, TimeSpan? purchaseWaitTimeout = null)
        {
            return new IAPService(
                store,
                processor ?? new ImmediateProcessor(),
                new[]
                {
                    new IAPProductDefinition(
                        ProductId,
                        IAPProductType.Consumable)
                },
                purchaseWaitTimeout);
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

        private static IAPPurchaseOrder CreateOrder(string orderId, bool isRestored = false, IReadOnlyList<string> productIds = null)
        {
            return new IAPPurchaseOrder(
                orderId, "transaction-" + orderId, productIds ?? new[] { ProductId }, "test", "receipt",
                string.Empty, isRestored, !isRestored);
        }

        private sealed class ControlledStore : IIAPStore
        {
            public IReadOnlyList<IAPProductSnapshot> Products => ProductsValue;
            public bool CanPurchase => CanPurchaseHandler?.Invoke() ?? CanPurchaseValue;
            public bool IsDegraded => IsDegradedValue;
            public string LastError => string.Empty;

            public IReadOnlyList<IAPProductSnapshot> ProductsValue =
                Array.Empty<IAPProductSnapshot>();
            public bool CanPurchaseValue;
            public Func<bool> CanPurchaseHandler;
            public bool IsDegradedValue;
            public int DisposeCount;
            public Action<string> UnsubscribeHandler;
            public readonly List<string> UnsubscribeAttempts = new List<string>();
            public Func<CancellationToken, Task> InitializeHandler;
            public Func<CancellationToken, Task> PurchaseHandler;
            public Func<CancellationToken, Task<IAPRestoreResult>> RestoreHandler;
            public Func<string, CancellationToken, Task> ConfirmHandler;
            public CancellationToken PurchaseToken;
            public CancellationToken RestoreToken;
            public int InitializeCount;
            public int PurchaseCount;
            public int RestoreCount;
            public CancellationToken InitializationToken;
            public readonly List<string> ConfirmedTokens =
                new List<string>();
            public readonly TaskCompletionSource<bool> Confirmation =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            private Action<IReadOnlyList<IAPProductSnapshot>> _productsChanged;
            private Action<IAPStoreOrder> _orderDiscovered;
            private Action<IAPStorePurchaseFailure> _purchaseFailed;
            private Action<string> _disconnected;

            public event Action<IReadOnlyList<IAPProductSnapshot>> ProductsChanged
            {
                add => _productsChanged += value;
                remove
                {
                    RecordUnsubscribe(nameof(ProductsChanged));
                    _productsChanged -= value;
                }
            }

            public event Action<IAPStoreOrder> OrderDiscovered
            {
                add => _orderDiscovered += value;
                remove
                {
                    RecordUnsubscribe(nameof(OrderDiscovered));
                    _orderDiscovered -= value;
                }
            }

            public event Action<IAPStorePurchaseFailure> PurchaseFailed
            {
                add => _purchaseFailed += value;
                remove
                {
                    RecordUnsubscribe(nameof(PurchaseFailed));
                    _purchaseFailed -= value;
                }
            }

            public event Action<string> Disconnected
            {
                add => _disconnected += value;
                remove
                {
                    RecordUnsubscribe(nameof(Disconnected));
                    _disconnected -= value;
                }
            }

            private void RecordUnsubscribe(string eventName)
            {
                UnsubscribeAttempts.Add(eventName);
                UnsubscribeHandler?.Invoke(eventName);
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
                PurchaseToken = cancellationToken;
                return PurchaseHandler?.Invoke(cancellationToken) ?? Task.CompletedTask;
            }

            public Task<IAPRestoreResult> RestoreAsync(
                CancellationToken cancellationToken = default)
            {
                RestoreCount++;
                RestoreToken = cancellationToken;
                return RestoreHandler?.Invoke(cancellationToken) ?? Task.FromResult(new IAPRestoreResult(true));
            }

            public Task ConfirmAsync(
                string orderToken,
                CancellationToken cancellationToken = default)
            {
                ConfirmedTokens.Add(orderToken);
                Confirmation.TrySetResult(true);
                return ConfirmHandler?.Invoke(orderToken, cancellationToken) ?? Task.CompletedTask;
            }

            public void PublishOrder(
                string token,
                IAPPurchaseOrder order)
            {
                _orderDiscovered?.Invoke(new IAPStoreOrder(token, order));
            }

            public void PublishProducts()
            {
                _productsChanged?.Invoke(ProductsValue);
            }

            public void PublishFailure(IAPStorePurchaseFailure failure)
            {
                _purchaseFailed?.Invoke(failure);
            }

            public void Disconnect(string message)
            {
                CanPurchaseValue = false;
                _disconnected?.Invoke(message);
            }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class ImmediateProcessor : IIAPPurchaseProcessor
        {
            public int ProcessCount { get; private set; }
            public Func<IAPPurchaseProcessingResult> ProcessHandler;

            public Task<IAPPurchaseProcessingResult> ProcessAsync(IAPPurchaseOrder order, CancellationToken cancellationToken = default)
            {
                ProcessCount++;
                return Task.FromResult(ProcessHandler?.Invoke() ?? IAPPurchaseProcessingResult.Fulfilled());
            }
        }

        private sealed class ControlledProcessingProcessor : IIAPPurchaseProcessor
        {
            public int ProcessCount { get; private set; }
            public CancellationToken ProcessingToken { get; private set; }
            public Func<IAPPurchaseOrder, CancellationToken, Task<IAPPurchaseProcessingResult>> Handler;

            public Task<IAPPurchaseProcessingResult> ProcessAsync(IAPPurchaseOrder order, CancellationToken cancellationToken = default)
            {
                ProcessCount++;
                ProcessingToken = cancellationToken;
                return Handler?.Invoke(order, cancellationToken) ?? Task.FromResult(IAPPurchaseProcessingResult.Deferred("retry"));
            }
        }

        private sealed class BlockingProcessor : IIAPPurchaseProcessor
        {
            private readonly TaskCompletionSource<
                IAPPurchaseProcessingResult> _completion =
                    new TaskCompletionSource<IAPPurchaseProcessingResult>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

            public int ProcessCount { get; private set; }
            public CancellationToken ProcessingToken { get; private set; }

            public Task<IAPPurchaseProcessingResult> ProcessAsync(IAPPurchaseOrder order, CancellationToken cancellationToken = default)
            {
                ProcessCount++;
                ProcessingToken = cancellationToken;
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
