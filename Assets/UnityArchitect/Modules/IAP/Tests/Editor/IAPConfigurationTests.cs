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

        [TestCase("initializationTimeoutSeconds", 1f, true)]
        [TestCase("initializationTimeoutSeconds", 300f, true)]
        [TestCase("initializationTimeoutSeconds", 0f, false)]
        [TestCase("initializationTimeoutSeconds", 301f, false)]
        [TestCase("callbackTimeoutSeconds", 1f, true)]
        [TestCase("callbackTimeoutSeconds", 300f, true)]
        [TestCase("callbackTimeoutSeconds", 0f, false)]
        [TestCase("callbackTimeoutSeconds", 301f, false)]
        public void Validate_WhenStoreTimeoutChanges_EnforcesSupportedRange(string propertyName, float seconds, bool valid)
        {
            var serialized = new SerializedObject(_configuration);
            serialized.FindProperty(propertyName).floatValue = seconds;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (valid)
            {
                Assert.DoesNotThrow(_configuration.Validate);
            }
            else
            {
                Assert.Throws<InvalidOperationException>(_configuration.Validate);
            }
        }

        [Test]
        public void PurchaseWaitTimeout_ByDefault_IsDisabled()
        {
            Assert.That(_configuration.EnablePurchaseWaitTimeout, Is.False);
            Assert.That(_configuration.PurchaseWaitTimeout, Is.Null);
        }

        [Test]
        public void PurchaseWaitTimeout_WhenEnabled_UsesDefaultDuration()
        {
            SerializedObject serialized = new SerializedObject(_configuration);
            serialized.FindProperty("enablePurchaseWaitTimeout").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.DoesNotThrow(_configuration.Validate);
            Assert.That(_configuration.EnablePurchaseWaitTimeout, Is.True);
            Assert.That(_configuration.PurchaseWaitTimeout, Is.EqualTo(TimeSpan.FromSeconds(120)));
        }

        [TestCase(1f)]
        [TestCase(300f)]
        public void PurchaseWaitTimeout_WhenEnabled_AcceptsConfiguredDuration(float seconds)
        {
            SetPurchaseWaitTimeout(true, seconds);

            Assert.DoesNotThrow(_configuration.Validate);
            Assert.That(_configuration.PurchaseWaitTimeout, Is.EqualTo(TimeSpan.FromSeconds(seconds)));
        }

        [TestCase(0f)]
        [TestCase(301f)]
        public void PurchaseWaitTimeout_WhenEnabled_RejectsInvalidDuration(float seconds)
        {
            SetPurchaseWaitTimeout(true, seconds);

            Assert.That(Assert.Throws<InvalidOperationException>(_configuration.Validate).Message, Does.Contain("purchase wait"));
        }

        [Test]
        public void PurchaseWaitTimeout_WhenDisabled_IgnoresInactiveDuration()
        {
            SetPurchaseWaitTimeout(false, 0f);

            Assert.DoesNotThrow(_configuration.Validate);
            Assert.That(_configuration.PurchaseWaitTimeout, Is.Null);
        }

        private void SetPurchaseWaitTimeout(bool enabled, float seconds)
        {
            SerializedObject serialized = new SerializedObject(_configuration);
            serialized.FindProperty("enablePurchaseWaitTimeout").boolValue = enabled;
            serialized.FindProperty("purchaseWaitTimeoutSeconds").floatValue = seconds;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
