using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Save;

namespace Game.Tests.Persistent.IAP
{
    [Timeout(5000)]
    public sealed class GameIAPPurchaseProcessorTests
    {
        private const string ProductId = "premium_access";
        private const string SaveKey = "iap_entitlement";

        [Test]
        public async Task Factory_WhenConfigured_ResolvesSaveAndPersistsGrant()
        {
            var save = new RecordingVersionedSaveService();
            GameIAPPurchaseProcessorFactory factory = CreateFactory();

            try
            {
                IIAPPurchaseProcessor processor = factory.CreateProcessor(
                    new TestServiceProvider(factory.CreateRepository(save)));
                IAPPurchaseProcessingResult result =
                    await processor.ProcessAsync(Order("order-1"));

                Assert.That(
                    result.Decision,
                    Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(save.LastKey, Is.EqualTo(SaveKey));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        [Test]
        public async Task ProcessAsync_WhenOrderRepeats_GrantsOnce()
        {
            var save = new RecordingVersionedSaveService();
            GameIAPPurchaseProcessor processor = CreateProcessor(save);

            IAPPurchaseProcessingResult first =
                await processor.ProcessAsync(Order("order-1"));
            IAPPurchaseProcessingResult second =
                await processor.ProcessAsync(Order("order-1"));

            Assert.That(
                first.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(
                second.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(save.SaveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task ProcessAsync_WhenRequestsOverlap_GrantsOnce()
        {
            var save = new RecordingVersionedSaveService
            {
                HoldSave = true,
            };
            GameIAPPurchaseProcessor processor = CreateProcessor(save);

            Task<IAPPurchaseProcessingResult> first =
                processor.ProcessAsync(Order("order-1"));
            await save.SaveStarted.Task;
            Task<IAPPurchaseProcessingResult> second =
                processor.ProcessAsync(Order("order-1"));

            Assert.That(second.IsCompleted, Is.False);
            save.CompleteSave();
            IAPPurchaseProcessingResult[] results =
                await Task.WhenAll(first, second);

            Assert.That(
                results,
                Has.All.Matches<IAPPurchaseProcessingResult>(result =>
                    result.Decision ==
                    IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(save.SaveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task IsGrantedAsync_AfterSharedProcessorGrants_ReportsOwnership()
        {
            var repository = new GameIAPEntitlementRepository(new RecordingVersionedSaveService(), SaveKey, ProductId);
            var processor = new GameIAPPurchaseProcessor(ProductId, repository);
            IGameEntitlement entitlement = repository;

            bool before = await entitlement.IsGrantedAsync();
            await processor.ProcessAsync(Order("order-1"));
            bool after = await entitlement.IsGrantedAsync();

            Assert.That(before, Is.False);
            Assert.That(after, Is.True);
            Assert.That(entitlement.ProductId, Is.EqualTo(ProductId));
        }

        [Test]
        public async Task ProcessAsync_WhenRepositoryRestarts_DoesNotGrantAgain()
        {
            var save = new RecordingVersionedSaveService();
            GameIAPPurchaseProcessor first = CreateProcessor(save);
            await first.ProcessAsync(Order("order-1"));

            GameIAPPurchaseProcessor restarted = CreateProcessor(save);
            IAPPurchaseProcessingResult result =
                await restarted.ProcessAsync(Order("order-1", true));

            Assert.That(
                result.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(save.SaveCount, Is.EqualTo(1));
            Assert.That(save.LoadCount, Is.EqualTo(2));
        }

        [Test]
        public async Task ProcessAsync_WhenSaveFails_DefersAndCanRetry()
        {
            var save = new RecordingVersionedSaveService
            {
                SaveFailure = new InvalidOperationException("save unavailable"),
            };
            GameIAPPurchaseProcessor processor = CreateProcessor(save);

            IAPPurchaseProcessingResult failed =
                await processor.ProcessAsync(Order("order-1"));
            save.SaveFailure = null;
            IAPPurchaseProcessingResult retried =
                await processor.ProcessAsync(Order("order-1"));

            Assert.That(
                failed.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Deferred));
            Assert.That(failed.Message, Does.Contain("save unavailable"));
            Assert.That(
                retried.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Fulfilled));
            Assert.That(save.SaveAttempts, Is.EqualTo(2));
            Assert.That(save.SaveCount, Is.EqualTo(1));
        }

        [TestCase(VersionedSaveLoadStatus.Corrupted)]
        [TestCase(VersionedSaveLoadStatus.NewerSchema)]
        public async Task ProcessAsync_WhenStoredStateIsInvalid_Defers(
            VersionedSaveLoadStatus status)
        {
            var save = new RecordingVersionedSaveService
            {
                LoadStatus = status,
            };
            GameIAPPurchaseProcessor processor = CreateProcessor(save);

            IAPPurchaseProcessingResult result =
                await processor.ProcessAsync(Order("order-1"));

            Assert.That(
                result.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Deferred));
            Assert.That(save.SaveAttempts, Is.Zero);
        }

        [Test]
        public async Task ProcessAsync_WhenCancelledBeforeLoad_DefersWithoutGrant()
        {
            var save = new RecordingVersionedSaveService();
            GameIAPPurchaseProcessor processor = CreateProcessor(save);
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            IAPPurchaseProcessingResult result = await processor.ProcessAsync(
                Order("order-1"),
                cancellation.Token);

            Assert.That(
                result.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Deferred));
            Assert.That(save.SaveAttempts, Is.Zero);
        }

        [Test]
        public async Task ProcessAsync_WhenProductDoesNotMatch_RejectsWithoutGrant()
        {
            var save = new RecordingVersionedSaveService();
            GameIAPPurchaseProcessor processor = CreateProcessor(save);

            IAPPurchaseProcessingResult result = await processor.ProcessAsync(
                new IAPPurchaseOrder(
                    "order-1",
                    "transaction-1",
                    new[] { "another_product" },
                    "test",
                    string.Empty,
                    string.Empty,
                    false,
                    true));

            Assert.That(
                result.Decision,
                Is.EqualTo(IAPPurchaseProcessingDecision.Rejected));
            Assert.That(save.LoadCount, Is.Zero);
            Assert.That(save.SaveAttempts, Is.Zero);
        }

        private static GameIAPPurchaseProcessorFactory CreateFactory()
        {
            GameIAPPurchaseProcessorFactory factory =
                ScriptableObject.CreateInstance<
                    GameIAPPurchaseProcessorFactory>();
            SerializedObject serialized = new SerializedObject(factory);
            serialized.FindProperty("entitlementProduct")
                .FindPropertyRelative("productId").stringValue = ProductId;
            serialized.FindProperty("saveKey").stringValue = SaveKey;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return factory;
        }

        private static GameIAPPurchaseProcessor CreateProcessor(
            IVersionedSaveService save)
        {
            var repository = new GameIAPEntitlementRepository(save, SaveKey, ProductId);
            return new GameIAPPurchaseProcessor(ProductId, repository);
        }

        private static IAPPurchaseOrder Order(
            string orderId,
            bool isRestored = false)
        {
            return new IAPPurchaseOrder(
                orderId,
                "transaction-1",
                new[] { ProductId },
                "test",
                string.Empty,
                string.Empty,
                isRestored,
                !isRestored);
        }

        private sealed class TestServiceProvider : IServiceProvider
        {
            private readonly GameIAPEntitlementRepository _repository;

            public TestServiceProvider(GameIAPEntitlementRepository repository)
            {
                _repository = repository;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(GameIAPEntitlementRepository)
                    ? _repository
                    : null;
            }
        }

        private sealed class RecordingVersionedSaveService :
            IVersionedSaveService
        {
            private object _value;
            private TaskCompletionSource<bool> _saveCompletion =
                NewCompletion();

            public bool HoldSave { get; set; }
            public Exception SaveFailure { get; set; }
            public VersionedSaveLoadStatus LoadStatus { get; set; } =
                VersionedSaveLoadStatus.NotFound;
            public int LoadCount { get; private set; }
            public int SaveAttempts { get; private set; }
            public int SaveCount { get; private set; }
            public string LastKey { get; private set; }
            public TaskCompletionSource<bool> SaveStarted { get; } =
                NewCompletion();

            public async Task SaveAsync<TValue>(
                string key,
                TValue value,
                int schemaVersion,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SaveAttempts++;
                LastKey = key;
                SaveStarted.TrySetResult(true);

                if (HoldSave)
                {
                    await _saveCompletion.Task;
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (SaveFailure != null)
                {
                    throw SaveFailure;
                }

                _value = value;
                LoadStatus = VersionedSaveLoadStatus.Succeeded;
                SaveCount++;
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key,
                int targetSchemaVersion,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                LoadCount++;
                TValue value = _value == null
                    ? default
                    : (TValue)_value;
                return Task.FromResult(
                    CreateLoadResult(
                        LoadStatus,
                        value,
                        targetSchemaVersion));
            }

            public void CompleteSave()
            {
                _saveCompletion.TrySetResult(true);
            }

            private static VersionedSaveLoadResult<TValue>
                CreateLoadResult<TValue>(
                    VersionedSaveLoadStatus status,
                    TValue value,
                    int schemaVersion)
            {
                return (VersionedSaveLoadResult<TValue>)
                    Activator.CreateInstance(
                        typeof(VersionedSaveLoadResult<TValue>),
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        new object[]
                        {
                            status,
                            value,
                            schemaVersion,
                            schemaVersion,
                            status == VersionedSaveLoadStatus.Succeeded
                                ? string.Empty
                                : status.ToString(),
                        },
                        null);
            }

            private static TaskCompletionSource<bool> NewCompletion()
            {
                return new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
    }
}
