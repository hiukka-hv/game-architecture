using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    [Timeout(5000)]
    public sealed class IAPConfigurationTests
    {
        private IAPConfiguration _configuration;
        private IAPCatalog _catalog;
        private TestPurchaseProcessor _processor;

        [SetUp]
        public void SetUp()
        {
            _configuration = ScriptableObject.CreateInstance<
                IAPConfiguration>();
            _catalog = ScriptableObject.CreateInstance<IAPCatalog>();
            _processor = ScriptableObject.CreateInstance<
                TestPurchaseProcessor>();

            SerializedObject catalogSerialized =
                new SerializedObject(_catalog);
            SerializedProperty entries =
                catalogSerialized.FindProperty("entries");
            entries.arraySize = 1;

            SerializedProperty entry =
                entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("id").stringValue = "coins_small";
            entry.FindPropertyRelative("productType").enumValueIndex =
                (int)IAPProductType.Consumable;
            entry.FindPropertyRelative("fallbackCurrencyCode").stringValue =
                "USD";
            catalogSerialized.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject serialized =
                new SerializedObject(_configuration);
            serialized.FindProperty("catalog").objectReferenceValue =
                _catalog;
            serialized.FindProperty("purchaseProcessor")
                .objectReferenceValue = _processor;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_configuration);
            UnityEngine.Object.DestroyImmediate(_catalog);
            UnityEngine.Object.DestroyImmediate(_processor);
        }

        [Test]
        public void Validate_AcceptsCompleteConfiguration()
        {
            Assert.DoesNotThrow(_configuration.Validate);
            Assert.That(
                _configuration.InitializationTimeout,
                Is.EqualTo(TimeSpan.FromSeconds(60d)));
            Assert.That(
                _configuration.CallbackTimeout,
                Is.EqualTo(TimeSpan.FromSeconds(30d)));
        }

        [Test]
        public void Validate_RejectsMissingPurchaseProcessor()
        {
            SerializedObject serialized =
                new SerializedObject(_configuration);
            serialized.FindProperty("purchaseProcessor")
                .objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_configuration.Validate);

            Assert.That(
                exception.Message,
                Does.Contain("Purchase Processor"));
        }

        [Test]
        public void Validate_RequiresVerifierOnlyWhenEnabled()
        {
            SerializedObject serialized =
                new SerializedObject(_configuration);
            serialized.FindProperty("useServerToServerVerification")
                .boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(_configuration.Validate);

            Assert.That(
                exception.Message,
                Does.Contain("Server Verification"));
        }

        [Test]
        public void Validate_WhenDependencyAwareFactoryAssigned_AcceptsFactory()
        {
            TestProcessorFactory factory = ScriptableObject.CreateInstance<
                TestProcessorFactory>();

            try
            {
                SerializedObject serialized =
                    new SerializedObject(_configuration);
                serialized.FindProperty("purchaseProcessor")
                    .objectReferenceValue = factory;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.DoesNotThrow(_configuration.Validate);
                Assert.That(
                    _configuration.PurchaseProcessorFactory,
                    Is.SameAs(factory));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(factory);
            }
        }

        private sealed class TestPurchaseProcessor :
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

        private sealed class TestProcessorFactory :
            UnityIAPPurchaseProcessorFactoryAsset
        {
            public override IIAPPurchaseProcessor CreateProcessor(
                IServiceProvider services)
            {
                return new RecordingProcessor();
            }
        }

        private sealed class RecordingProcessor : IIAPPurchaseProcessor
        {
            public Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(
                    IAPPurchaseProcessingResult.Fulfilled());
            }
        }
    }
}
