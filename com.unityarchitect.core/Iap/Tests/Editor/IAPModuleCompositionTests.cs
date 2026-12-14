using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    [Timeout(5000)]
    public sealed class IAPModuleCompositionTests
    {
        private IAPCatalog _catalog;
        private IAPConfiguration _configuration;

        [SetUp]
        public void SetUp()
        {
            _catalog = CreateCatalog();
            _configuration = ScriptableObject.CreateInstance<
                IAPConfiguration>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_configuration);
            UnityEngine.Object.DestroyImmediate(_catalog);
        }

        [Test]
        public void Module_WhenFactoryConfigured_ResolvesOneInjectedProcessor()
        {
            ProcessorFactory factory = ScriptableObject.CreateInstance<
                ProcessorFactory>();
            var dependency = new TestDependency();

            try
            {
                Configure(factory);
                var builder = new ApplicationBuilder();
                builder.Services.AddSingleton(dependency);
                new UnityIAPModule(_configuration)
                    .ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    IIAPPurchaseProcessor first = application.Services
                        .GetRequiredService<IIAPPurchaseProcessor>();
                    IIAPPurchaseProcessor second = application.Services
                        .GetRequiredService<IIAPPurchaseProcessor>();

                    Assert.That(first, Is.SameAs(second));
                    Assert.That(factory.CreateCount, Is.EqualTo(1));
                    Assert.That(factory.Dependency, Is.SameAs(dependency));
                }

                Assert.That(factory.Processor.DisposeCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        [Test]
        public void Module_WhenLegacyAssetConfigured_PreservesLegacyBehavior()
        {
            LegacyProcessor processor = ScriptableObject.CreateInstance<
                LegacyProcessor>();

            try
            {
                var builder = new ApplicationBuilder();
                new UnityIAPModule(_catalog, processor)
                    .ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    Assert.That(
                        application.Services.GetRequiredService<
                            IIAPPurchaseProcessor>(),
                        Is.SameAs(processor));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(processor);
            }
        }

        [Test]
        public async Task Module_WhenVerificationEnabled_VerifiesBeforeFulfillment()
        {
            ProcessorFactory processorFactory =
                ScriptableObject.CreateInstance<ProcessorFactory>();
            VerificationFactory verificationFactory =
                ScriptableObject.CreateInstance<VerificationFactory>();

            try
            {
                Configure(
                    processorFactory,
                    verificationFactory,
                    true);
                var builder = new ApplicationBuilder();
                builder.Services.AddSingleton(new TestDependency());
                new UnityIAPModule(_configuration)
                    .ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    IIAPPurchaseProcessor processor = application.Services
                        .GetRequiredService<IIAPPurchaseProcessor>();
                    IAPPurchaseProcessingResult result =
                        await processor.ProcessAsync(CreateOrder());

                    Assert.That(
                        result.Decision,
                        Is.EqualTo(
                            IAPPurchaseProcessingDecision.Fulfilled));
                    Assert.That(
                        verificationFactory.Verifier.VerifyCount,
                        Is.EqualTo(1));
                    Assert.That(
                        processorFactory.Processor.ProcessCount,
                        Is.EqualTo(1));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(verificationFactory);
                UnityEngine.Object.DestroyImmediate(processorFactory);
            }
        }

        [Test]
        public async Task Module_EditorSimulation_SkipsOnlyBackendVerification()
        {
            ProcessorFactory processorFactory =
                ScriptableObject.CreateInstance<ProcessorFactory>();
            VerificationFactory verificationFactory =
                ScriptableObject.CreateInstance<VerificationFactory>();

            try
            {
                Configure(
                    processorFactory,
                    verificationFactory,
                    true);
                var builder = new ApplicationBuilder();
                builder.Services.AddSingleton(new TestDependency());
                new UnityIAPModule(_configuration)
                    .ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    IIAPPurchaseProcessor processor = application.Services
                        .GetRequiredService<IIAPPurchaseProcessor>();
                    IAPStoreOrder editorOrder =
                        IAPEditorPurchaseSimulation.CreateOrder(
                            "coins_small");
                    IAPPurchaseProcessingResult result =
                        await processor.ProcessAsync(editorOrder.Order);

                    Assert.That(
                        result.Decision,
                        Is.EqualTo(
                            IAPPurchaseProcessingDecision.Fulfilled));
                    Assert.That(
                        verificationFactory.Verifier.VerifyCount,
                        Is.Zero,
                        "Editor simulation must not call a real backend.");
                    Assert.That(
                        processorFactory.Processor.ProcessCount,
                        Is.EqualTo(1),
                        "Editor simulation still exercises fulfillment.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(verificationFactory);
                UnityEngine.Object.DestroyImmediate(processorFactory);
            }
        }

        [Test]
        public void Module_WhenVerificationEnabled_DisposesInnerVerifierAndFulfillmentOnce()
        {
            ProcessorFactory processorFactory = ScriptableObject.CreateInstance<ProcessorFactory>();
            VerificationFactory verificationFactory = ScriptableObject.CreateInstance<VerificationFactory>();

            try
            {
                Configure(processorFactory, verificationFactory, true);
                var builder = new ApplicationBuilder();
                builder.Services.AddSingleton(new TestDependency());
                new UnityIAPModule(_configuration).ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    Assert.That(application.Services.GetRequiredService<IIAPPurchaseProcessor>(), Is.Not.Null);
                    Assert.That(application.Services.GetRequiredService<IIAPPurchaseVerifier>(), Is.Not.Null);
                }

                Assert.That(verificationFactory.Verifier.DisposeCount, Is.EqualTo(1));
                Assert.That(processorFactory.Processor.DisposeCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(verificationFactory);
                UnityEngine.Object.DestroyImmediate(processorFactory);
            }
        }

        [Test]
        public void Module_WhenFactoryReturnsNull_FailsOnFirstResolution()
        {
            NullProcessorFactory factory = ScriptableObject.CreateInstance<
                NullProcessorFactory>();

            try
            {
                Configure(factory);
                var builder = new ApplicationBuilder();
                new UnityIAPModule(_configuration)
                    .ConfigureServices(builder.Services);

                using (IApplication application = builder.Build())
                {
                    InvalidOperationException exception = Assert.Throws<
                        InvalidOperationException>(
                        () => application.Services.GetRequiredService<
                            IIAPPurchaseProcessor>());

                    Assert.That(
                        exception.Message,
                        Does.Contain(
                            typeof(IIAPPurchaseProcessor).FullName));
                    Assert.That(exception.InnerException, Is.Not.Null);
                    Assert.That(
                        exception.InnerException.Message,
                        Does.Contain("returned no processor"));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        private void Configure(
            UnityIAPPurchaseProcessorFactoryAsset processorFactory,
            UnityIAPServerVerificationFactoryAsset verificationFactory = null,
            bool useVerification = false)
        {
            SerializedObject serialized =
                new SerializedObject(_configuration);
            serialized.FindProperty("catalog").objectReferenceValue =
                _catalog;
            serialized.FindProperty("purchaseProcessor")
                .objectReferenceValue = processorFactory;
            serialized.FindProperty("useServerToServerVerification")
                .boolValue = useVerification;
            serialized.FindProperty("serverVerification")
                .objectReferenceValue = verificationFactory;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static IAPCatalog CreateCatalog()
        {
            IAPCatalog catalog = ScriptableObject.CreateInstance<IAPCatalog>();
            SerializedObject serialized = new SerializedObject(catalog);
            SerializedProperty entries = serialized.FindProperty("entries");
            entries.arraySize = 1;
            SerializedProperty entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("id").stringValue = "coins_small";
            entry.FindPropertyRelative("productType").enumValueIndex =
                (int)IAPProductType.Consumable;
            entry.FindPropertyRelative("fallbackCurrencyCode").stringValue =
                "USD";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private static IAPPurchaseOrder CreateOrder()
        {
            return new IAPPurchaseOrder(
                "order-1",
                "transaction-1",
                new[] { "coins_small" },
                "test",
                "receipt",
                string.Empty,
                false,
                true);
        }

        private sealed class TestDependency
        {
        }

        private sealed class ProcessorFactory :
            UnityIAPPurchaseProcessorFactoryAsset
        {
            public int CreateCount { get; private set; }
            public TestDependency Dependency { get; private set; }
            public RecordingProcessor Processor { get; private set; }

            public override IIAPPurchaseProcessor CreateProcessor(
                IServiceProvider services)
            {
                CreateCount++;
                Dependency = services.GetRequiredService<TestDependency>();
                Processor = new RecordingProcessor();
                return Processor;
            }
        }

        private sealed class VerificationFactory :
            UnityIAPServerVerificationFactoryAsset
        {
            public RecordingVerifier Verifier { get; private set; }

            public override IIAPPurchaseVerifier CreateVerifier(
                IServiceProvider services)
            {
                Verifier = new RecordingVerifier();
                return Verifier;
            }
        }

        private sealed class NullProcessorFactory :
            UnityIAPPurchaseProcessorFactoryAsset
        {
            public override IIAPPurchaseProcessor CreateProcessor(
                IServiceProvider services)
            {
                return null;
            }
        }

        private sealed class LegacyProcessor :
            UnityIAPPurchaseProcessorAsset
        {
            public override Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(
                    IAPPurchaseProcessingResult.Fulfilled());
            }
        }

        private sealed class RecordingProcessor :
            IIAPPurchaseProcessor,
            IDisposable
        {
            public int ProcessCount { get; private set; }
            public int DisposeCount { get; private set; }

            public Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                ProcessCount++;
                return Task.FromResult(
                    IAPPurchaseProcessingResult.Fulfilled());
            }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class RecordingVerifier : IIAPPurchaseVerifier, IDisposable
        {
            public int VerifyCount { get; private set; }
            public int DisposeCount { get; private set; }

            public Task<IAPPurchaseVerificationResult> VerifyAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                VerifyCount++;
                return Task.FromResult(
                    IAPPurchaseVerificationResult.Verified());
            }

            public void Dispose()
            {
                DisposeCount++;
            }
        }
    }
}
